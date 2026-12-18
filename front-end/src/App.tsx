import { useCallback, useEffect, useRef, useState } from 'react'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { fetchComments, searchComments } from './api/commentsApi'
import type {
  AttachmentDto,
  CommentSearchHitDto,
  CommentSortField,
  CommentThreadDto,
  PagedResult,
  SortDirection,
} from './api/types'
import { AttachmentModal } from './components/AttachmentModal'
import { CommentForm } from './components/CommentForm'
import { CommentNode } from './components/CommentNode'
import { CommentsTable } from './components/CommentsTable'
import { sanitizeSearchHighlight } from './utils/sanitizeHtml'

const PAGE_SIZE = 25

const EMPTY_RESULT: PagedResult<CommentThreadDto> = {
  items: [],
  page: 1,
  pageSize: PAGE_SIZE,
  totalCount: 0,
  totalPages: 0,
}

function App() {
  const [sortBy, setSortBy] = useState<CommentSortField>('createdAt')
  const [sortDir, setSortDir] = useState<SortDirection>('desc')
  const [page, setPage] = useState(1)
  const [reloadKey, setReloadKey] = useState(0)
  const [replyTarget, setReplyTarget] = useState<CommentThreadDto | null>(null)
  const [activeAttachment, setActiveAttachment] = useState<AttachmentDto | null>(null)

  const [data, setData] = useState<PagedResult<CommentThreadDto>>(EMPTY_RESULT)
  const [settledKey, setSettledKey] = useState('')
  const [error, setError] = useState<string | null>(null)

  const [newCommentsCount, setNewCommentsCount] = useState(0)
  const ownCreatedIdsRef = useRef<Set<string>>(new Set())

  const [searchQuery, setSearchQuery] = useState('')
  const [searchResults, setSearchResults] = useState<CommentSearchHitDto[]>([])
  const [isSearching, setIsSearching] = useState(false)



  const requestKey = `${sortBy}:${sortDir}:${page}:${reloadKey}`
  const isLoading = settledKey !== requestKey

  useEffect(() => {
    const controller = new AbortController()

    fetchComments(
      { sortBy, sortDir, page, pageSize: PAGE_SIZE },
      controller.signal,
    )
      .then((result) => {
        setData(result)
        setError(null)
        setSettledKey(requestKey)
      })
      .catch((err: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        const message =
          err instanceof Error ? err.message : 'Ошибка загрузки комментариев'
        setError(message)
        setSettledKey(requestKey)
      })

    return () => controller.abort()
  }, [sortBy, sortDir, page, requestKey])

  const handleSortChange = useCallback(
    (field: CommentSortField) => {
      if (field === sortBy) {
        setSortDir((prev) => (prev === 'desc' ? 'asc' : 'desc'))
      } else {
        setSortBy(field)
        setSortDir(field === 'createdAt' ? 'desc' : 'asc')
      }
      setPage(1)
    },
    [sortBy],
  )

  const handleReply = useCallback((comment: CommentThreadDto) => {
    setReplyTarget((prev) => {
      const next = prev?.id === comment.id ? null : comment
      if (next) {
        document
          .getElementById('comment-form-section')
          ?.scrollIntoView({ behavior: 'smooth', block: 'start' })
      }
      return next
    })
  }, [])

  const handleCommentCreated = useCallback((createdCommentId: string) => {
    ownCreatedIdsRef.current.add(createdCommentId)
    setNewCommentsCount(0)
    setPage(1)
    setReloadKey((k) => k + 1)
  }, [])

  const handleShowNewComments = useCallback(() => {
    setNewCommentsCount(0)
    setPage(1)
    setReloadKey((k) => k + 1)
  }, [])

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/comments')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    connection.on(
      'CommentCreated',
      (payload: { commentId: string; authorUserName: string }) => {
        if (ownCreatedIdsRef.current.delete(payload.commentId)) {
          return
        }
        setNewCommentsCount((count) => count + 1)
      },
    )

    void connection.start().catch(() => {
      // Игнорируем отмену подключения при размонтировании в React StrictMode
    })

    return () => {
      connection.off('CommentCreated')
      void connection.stop()
    }
  }, [])

    useEffect(() => {
    const trimmed = searchQuery.trim()
    if (!trimmed) {
      setSearchResults([])
      setIsSearching(false)
      return
    }

    const controller = new AbortController()
    const timer = window.setTimeout(() => {
      setIsSearching(true)
      searchComments(trimmed, 20, controller.signal)
        .then((hits) => {
          setSearchResults(hits)
          setIsSearching(false)
        })
        .catch(() => {
          if (!controller.signal.aborted) {
            setIsSearching(false)
          }
        })
    }, 350)

    return () => {
      window.clearTimeout(timer)
      controller.abort()
    }
  }, [searchQuery])


  return (
    <main className="container">
      <header className="page-header">
        <h1>Комментарии</h1>
      </header>

      <CommentForm
        replyTarget={replyTarget}
        onCancelReply={() => setReplyTarget(null)}
        onCommentCreated={handleCommentCreated}
      />

      {error && (
        <div className="error-banner" role="alert">
          <span>Не удалось загрузить комментарии: {error}</span>
          <button
            type="button"
            className="retry-button"
            onClick={() => setReloadKey((k) => k + 1)}
          >
            Повторить
          </button>
        </div>
      )}

      <section className="search-section" aria-label="Поиск по комментариям">
        <div className="search-bar">
          <input
            type="search"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder="Поиск по тексту, имени или email..."
            aria-label="Поиск по комментариям"
          />
          {searchQuery && (
            <button
              type="button"
              className="retry-button"
              onClick={() => setSearchQuery('')}
            >
              Очистить
            </button>
          )}
        </div>

        {searchQuery.trim() && (
          <div className="search-results">
            {isSearching ? (
              <p>Поиск...</p>
            ) : searchResults.length === 0 ? (
              <p>Ничего не найдено.</p>
            ) : (
              <ul className="search-results-list">
                {searchResults.map((hit) => (
                  <li key={hit.commentId} className="search-hit">
                    <div className="search-hit-meta">
                      <strong>{hit.userName}</strong> ({hit.email})
                    </div>
                    <div
                      className="search-hit-text"
                      dangerouslySetInnerHTML={{
                        __html: sanitizeSearchHighlight(hit.highlightedText),
                      }}
                    />
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
      </section>

      <CommentsTable
        items={data.items}
        sortBy={sortBy}
        sortDir={sortDir}
        page={page}
        totalPages={data.totalPages}
        totalCount={data.totalCount}
        isLoading={isLoading}
        onSortChange={handleSortChange}
        onPageChange={setPage}
      />

      {data.items.length > 0 && (
        <section className="threads-section" aria-label="Ветки обсуждения">
          <h2 className="section-title">Ветки комментариев</h2>
          <div className="threads-list">
            {data.items.map((rootComment) => (
              <CommentNode
                key={rootComment.id}
                comment={rootComment}
                activeReplyId={replyTarget?.id ?? null}
                onReply={handleReply}
                onOpenAttachment={setActiveAttachment}
              />
            ))}
          </div>
        </section>
      )}

        {newCommentsCount > 0 && (
        <div className="realtime-banner" role="status">
          <span>
            Появились новые комментарии ({newCommentsCount})
          </span>
          <button
            type="button"
            className="retry-button"
            onClick={handleShowNewComments}
          >
            Показать
          </button>
        </div>
      )}

      <AttachmentModal
        attachment={activeAttachment}
        onClose={() => setActiveAttachment(null)}
      />
    </main>
  )
}

export default App
