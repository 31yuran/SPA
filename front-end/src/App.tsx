import { useEffect, useState } from 'react'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { fetchComments, searchComments } from './api/commentsApi'
import {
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
  const [reloadCount, setReloadCount] = useState(0)
  const [replyTarget, setReplyTarget] = useState<CommentThreadDto | null>(null)
  const [activeAttachment, setActiveAttachment] = useState<AttachmentDto | null>(null)

  const [data, setData] = useState<PagedResult<CommentThreadDto>>(EMPTY_RESULT)
  const [isLoading, setIsLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const [newCommentsCount, setNewCommentsCount] = useState(0)

  const [searchQuery, setSearchQuery] = useState('')
  const [searchResults, setSearchResults] = useState<CommentSearchHitDto[]>([])
  const [isSearching, setIsSearching] = useState(false)

  useEffect(() => {
    let cancelled = false

    async function loadComments() {
      setIsLoading(true)
      try {
        const result = await fetchComments({
          sortBy,
          sortDir,
          page,
          pageSize: PAGE_SIZE,
        })
        if (!cancelled) {
          setData(result)
          setError(null)
        }
      } catch (err) {
        if (!cancelled) {
          const message =
            err instanceof Error ? err.message : 'Ошибка загрузки комментариев'
          setError(message)
        }
      } finally {
        if (!cancelled) {
          setIsLoading(false)
        }
      }
    }

    loadComments()

    return () => {
      cancelled = true
    }
  }, [sortBy, sortDir, page, reloadCount])

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/comments')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    connection.on('CommentCreated', () => {
      setNewCommentsCount((count) => count + 1)
    })

    connection.start().catch(() => {})

    return () => {
      connection.off('CommentCreated')
      connection.stop()
    }
  }, [])

  useEffect(() => {
    const trimmed = searchQuery.trim()
    if (!trimmed) {
      return
    }

    let cancelled = false
    const timer = window.setTimeout(async () => {
      setIsSearching(true)
      try {
        const hits = await searchComments(trimmed, 20)
        if (!cancelled) {
          setSearchResults(hits)
        }
      } catch {
        if (!cancelled) {
          setSearchResults([])
        }
      } finally {
        if (!cancelled) {
          setIsSearching(false)
        }
      }
    }, 350)

    return () => {
      cancelled = true
      window.clearTimeout(timer)
    }
  }, [searchQuery])

  function handleSearchInput(value: string) {
    setSearchQuery(value)
    if (!value.trim()) {
      setSearchResults([])
      setIsSearching(false)
    }
  }

  function handleSortChange(field: CommentSortField) {
    if (field === sortBy) {
      setSortDir(sortDir === 'desc' ? 'asc' : 'desc')
    } else {
      setSortBy(field)
      setSortDir(field === 'createdAt' ? 'desc' : 'asc')
    }
    setPage(1)
  }

  function handleReply(comment: CommentThreadDto) {
    if (replyTarget?.id === comment.id) {
      setReplyTarget(null)
      return
    }

    setReplyTarget(comment)
    document
      .getElementById('comment-form-section')
      ?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }

  function handleRefreshComments() {
    setNewCommentsCount(0)
    setPage(1)
    setReloadCount((count) => count + 1)
  }

  return (
    <main className="container">
      <header className="page-header">
        <h1>Комментарии</h1>
      </header>

      <CommentForm
        replyTarget={replyTarget}
        onCancelReply={() => setReplyTarget(null)}
        onCommentCreated={handleRefreshComments}
      />

      {error && (
        <div className="error-banner" role="alert">
          <span>Не удалось загрузить комментарии: {error}</span>
          <button
            type="button"
            className="retry-button"
            onClick={() => setReloadCount((count) => count + 1)}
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
            onChange={(e) => handleSearchInput(e.target.value)}
            placeholder="Поиск по тексту, имени или email..."
            aria-label="Поиск по комментариям"
          />
          {searchQuery && (
            <button
              type="button"
              className="retry-button"
              onClick={() => handleSearchInput('')}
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
            onClick={handleRefreshComments}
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
