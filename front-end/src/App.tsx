import { useEffect, useRef, useState } from 'react'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import {
  deleteAllComments,
  fetchComments,
  fillCommentsDb,
  filterCommentsGraphQl,
  searchComments,
} from './api/commentsApi'
import {
  AttachmentDto,
  CommentFilterValues,
  CommentSearchHitDto,
  CommentSortField,
  CommentThreadDto,
  GraphQlExecutedQuery,
  PagedResult,
  SortDirection,
} from './api/types'
import { AttachmentModal } from './components/AttachmentModal'
import {
  CommentFilterPopover,
  FilterSubmitPayload,
} from './components/CommentFilterPopover'
import { CommentForm } from './components/CommentForm'
import { CommentNode } from './components/CommentNode'
import { CommentsTable } from './components/CommentsTable'
import { sanitizeSearchHighlight } from './utils/sanitizeHtml'

const DEFAULT_PAGE_SIZE = 25

const EMPTY_FILTER: CommentFilterValues = {
  userName: '',
  email: '',
  dateFrom: '',
  dateTo: '',
}

const EMPTY_RESULT: PagedResult<CommentThreadDto> = {
  items: [],
  page: 1,
  pageSize: DEFAULT_PAGE_SIZE,
  totalCount: 0,
  totalPages: 0,
}

function App() {
  const [sortBy, setSortBy] = useState<CommentSortField>('createdAt')
  const [sortDir, setSortDir] = useState<SortDirection>('desc')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)
  const [reloadCount, setReloadCount] = useState(0)
  const [replyTarget, setReplyTarget] = useState<CommentThreadDto | null>(null)
  const [activeAttachment, setActiveAttachment] = useState<AttachmentDto | null>(null)

  const [isFilterOpen, setIsFilterOpen] = useState(false)
  const [isGraphQlFilterActive, setIsGraphQlFilterActive] = useState(false)
  const [activeFilter, setActiveFilter] = useState<CommentFilterValues>(EMPTY_FILTER)
  const [lastGraphQlQuery, setLastGraphQlQuery] = useState<GraphQlExecutedQuery | null>(null)
  const filterAnchorRef = useRef<HTMLDivElement | null>(null)

  const [data, setData] = useState<PagedResult<CommentThreadDto>>(EMPTY_RESULT)
  const [isLoading, setIsLoading] = useState(false)
  const [isMutatingDb, setIsMutatingDb] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const [newCommentsCount, setNewCommentsCount] = useState(0)
  const [lastRealtimeAuthor, setLastRealtimeAuthor] = useState<string | null>(null)

  const [searchQuery, setSearchQuery] = useState('')
  const [searchResults, setSearchResults] = useState<CommentSearchHitDto[]>([])
  const [isSearching, setIsSearching] = useState(false)

  useEffect(() => {
    let cancelled = false

    async function loadComments() {
      setIsLoading(true)
      try {
        if (isGraphQlFilterActive) {
          const { result, executed } = await filterCommentsGraphQl({
            userName: activeFilter.userName,
            email: activeFilter.email,
            dateFrom: activeFilter.dateFrom,
            dateTo: activeFilter.dateTo,
            sortBy,
            sortDir,
            page,
            pageSize,
          })
          if (!cancelled) {
            setData(result)
            setLastGraphQlQuery(executed)
            setError(null)
          }
        } else {
          const result = await fetchComments({
            sortBy,
            sortDir,
            page,
            pageSize,
          })
          if (!cancelled) {
            setData(result)
            setLastGraphQlQuery(null)
            setError(null)
          }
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
  }, [
    sortBy,
    sortDir,
    page,
    pageSize,
    reloadCount,
    isGraphQlFilterActive,
    activeFilter,
  ])

  useEffect(() => {
    let disposed = false
    let retryTimer: number | undefined
    let startPromise: Promise<void> | null = null

    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/comments')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    connection.on('CommentCreated', (payload?: { authorUserName?: string }) => {
      setNewCommentsCount((count) => count + 1)
      if (payload?.authorUserName) {
        setLastRealtimeAuthor(payload.authorUserName)
      }
    })

    async function startConnection() {
      if (disposed) {
        return
      }

      try {
        startPromise = connection.start()
        await startPromise
      } catch (err) {
        if (!disposed) {
          console.warn('SignalR connection failed, retrying in 3s...', err)
          retryTimer = window.setTimeout(startConnection, 3000)
        }
      }
    }

    startConnection()

    return () => {
      disposed = true
      if (retryTimer !== undefined) {
        window.clearTimeout(retryTimer)
      }
      connection.off('CommentCreated')
      Promise.resolve(startPromise)
        .catch(() => {})
        .finally(() => {
          connection.stop().catch(() => {})
        })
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
    setLastRealtimeAuthor(null)
    setPage(1)
    setReloadCount((count) => count + 1)
  }

  function handleCommentSubmitted() {
    setPage(1)
    setReloadCount((count) => count + 1)
  }

  function handleDismissRealtimeNotice() {
    setNewCommentsCount(0)
    setLastRealtimeAuthor(null)
  }

  function handleApplyFilter(payload: FilterSubmitPayload) {
    setActiveFilter(payload.filter)
    setSortBy(payload.sortBy)
    setSortDir(payload.sortDir)
    setPageSize(payload.pageSize)
    setPage(1)
    setIsGraphQlFilterActive(true)
    setIsFilterOpen(false)
    setReloadCount((count) => count + 1)
  }

  function handleResetFilter() {
    setActiveFilter(EMPTY_FILTER)
    setIsGraphQlFilterActive(false)
    setLastGraphQlQuery(null)
    setPageSize(DEFAULT_PAGE_SIZE)
    setPage(1)
    setIsFilterOpen(false)
  }

  async function handleFillDb() {
    setIsMutatingDb(true)
    try {
      await fillCommentsDb(25)
      setReplyTarget(null)
      handleDismissRealtimeNotice()
      setPage(1)
      setError(null)
      setReloadCount((count) => count + 1)
    } catch (err) {
      const message =
        err instanceof Error ? err.message : 'Ошибка заполнения базы комментариев'
      setError(message)
    } finally {
      setIsMutatingDb(false)
    }
  }

  async function handleDeleteAll() {
    if (!window.confirm('Удалить все комментарии?')) {
      return
    }

    setIsMutatingDb(true)
    try {
      await deleteAllComments()
      setReplyTarget(null)
      setSearchQuery('')
      setSearchResults([])
      handleDismissRealtimeNotice()
      setPage(1)
      setError(null)
      setReloadCount((count) => count + 1)
    } catch (err) {
      const message =
        err instanceof Error ? err.message : 'Ошибка удаления комментариев'
      setError(message)
    } finally {
      setIsMutatingDb(false)
    }
  }

  const activeFilterChips: string[] = []
  if (activeFilter.userName) {
    activeFilterChips.push(`Автор: ${activeFilter.userName}`)
  }
  if (activeFilter.email) {
    activeFilterChips.push(`E-mail: ${activeFilter.email}`)
  }
  if (activeFilter.dateFrom) {
    activeFilterChips.push(`С: ${activeFilter.dateFrom}`)
  }
  if (activeFilter.dateTo) {
    activeFilterChips.push(`По: ${activeFilter.dateTo}`)
  }
  if (pageSize !== DEFAULT_PAGE_SIZE) {
    activeFilterChips.push(`На странице: ${pageSize}`)
  }

  return (
    <main className="container">
      <header className="page-header">
        <h1>Комментарии</h1>
      </header>

      <CommentForm
        replyTarget={replyTarget}
        onCancelReply={() => setReplyTarget(null)}
        onCommentCreated={handleCommentSubmitted}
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
            className="search-input"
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
          <div className="filter-anchor" ref={filterAnchorRef}>
            <button
              type="button"
              className={`filter-button ${isGraphQlFilterActive ? 'active' : ''}`}
              aria-expanded={isFilterOpen}
              aria-haspopup="dialog"
              onClick={() => setIsFilterOpen((open) => !open)}
            >
              Фильтр{isGraphQlFilterActive ? ' (GraphQL)' : ''}
            </button>

            {isFilterOpen && (
              <CommentFilterPopover
                anchorRef={filterAnchorRef}
                initialFilter={activeFilter}
                initialSortBy={sortBy}
                initialSortDir={sortDir}
                initialPageSize={pageSize}
                onClose={() => setIsFilterOpen(false)}
                onApply={handleApplyFilter}
                onReset={handleResetFilter}
              />
            )}
          </div>

          <button
            type="button"
            className="secondary-button"
            onClick={handleFillDb}
            disabled={isLoading || isMutatingDb}
          >
            {isMutatingDb ? 'Выполняется...' : 'Заполнить БД'}
          </button>

          <button
            type="button"
            className="danger-button"
            onClick={handleDeleteAll}
            disabled={isLoading || isMutatingDb}
          >
            Удалить все
          </button>
        </div>

        {isGraphQlFilterActive && (
          <div className="graphql-status-bar" role="status">
            <div className="graphql-status-summary">
              <span className="graphql-badge">GraphQL · filterComments</span>
              {activeFilterChips.length > 0 ? (
                activeFilterChips.map((chip) => (
                  <span key={chip} className="filter-chip">
                    {chip}
                  </span>
                ))
              ) : (
                <span className="filter-chip">Без ограничений по полям</span>
              )}
              <button
                type="button"
                className="retry-button"
                onClick={handleResetFilter}
              >
                Сбросить фильтр
              </button>
            </div>

            {lastGraphQlQuery && (
              <details className="graphql-inspector">
                <summary>Показать GraphQL-запрос</summary>
                <div className="graphql-inspector-content">
                  <div className="graphql-code-block">
                    <div className="graphql-code-label">Query (POST /graphql)</div>
                    <pre className="graphql-code">{lastGraphQlQuery.query}</pre>
                  </div>
                  <div className="graphql-code-block">
                    <div className="graphql-code-label">Variables</div>
                    <pre className="graphql-code">
                      {JSON.stringify(lastGraphQlQuery.variables, null, 2)}
                    </pre>
                  </div>
                </div>
              </details>
            )}
          </div>
        )}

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

      {(data.items.length > 0 || newCommentsCount > 0) && (
        <section className="threads-section" aria-label="Ветки обсуждения">
          <div className="threads-header">
            <h2 className="section-title">Ветки комментариев</h2>
            {newCommentsCount > 0 && (
              <div className="realtime-inline-notice" role="status">
                <span>
                  Новых комментариев (SignalR): {newCommentsCount}
                  {lastRealtimeAuthor ? ` · от ${lastRealtimeAuthor}` : ''}
                </span>
                <button
                  type="button"
                  className="retry-button"
                  onClick={handleRefreshComments}
                >
                  Обновить
                </button>
                <button
                  type="button"
                  className="retry-button"
                  aria-label="Скрыть уведомление"
                  onClick={handleDismissRealtimeNotice}
                >
                  ✕
                </button>
              </div>
            )}
          </div>
          {data.items.length > 0 && (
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
          )}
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
