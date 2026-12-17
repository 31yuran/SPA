import { useCallback, useEffect, useState } from 'react'
import { fetchComments } from './api/commentsApi'
import type {
  AttachmentDto,
  CommentSortField,
  CommentThreadDto,
  PagedResult,
  SortDirection,
} from './api/types'
import { AttachmentModal } from './components/AttachmentModal'
import { CommentForm } from './components/CommentForm'
import { CommentNode } from './components/CommentNode'
import { CommentsTable } from './components/CommentsTable'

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
  const [activeAttachment, setActiveAttachment] =
    useState<AttachmentDto | null>(null)

  const [data, setData] = useState<PagedResult<CommentThreadDto>>(EMPTY_RESULT)
  const [settledKey, setSettledKey] = useState('')
  const [error, setError] = useState<string | null>(null)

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

  const handleCommentCreated = useCallback(() => {
    setPage(1)
    setReloadKey((k) => k + 1)
  }, [])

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

      <AttachmentModal
        attachment={activeAttachment}
        onClose={() => setActiveAttachment(null)}
      />
    </main>
  )
}

export default App
