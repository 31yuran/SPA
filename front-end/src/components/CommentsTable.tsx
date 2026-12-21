import { useState } from 'react'
import {
  CommentSortField,
  CommentThreadDto,
  SortDirection,
} from '../api/types'
import { formatCommentDate } from '../utils/formatDate'

interface CommentsTableProps {
  items: CommentThreadDto[]
  sortBy: CommentSortField
  sortDir: SortDirection
  page: number
  totalPages: number
  totalCount: number
  isLoading: boolean
  onSortChange: (field: CommentSortField) => void
  onPageChange: (nextPage: number) => void
}

const SORTABLE_COLUMNS: { field: CommentSortField; label: string }[] = [
  { field: 'userName', label: 'User Name' },
  { field: 'email', label: 'E-mail' },
  { field: 'createdAt', label: 'Дата' },
]

function extractPlainTextPreview(sanitizedHtml: string): string {
  const stripped = sanitizedHtml.replace(/<[^>]*>/g, '')
  return stripped.length > 140 ? `${stripped.slice(0, 140)}…` : stripped
}

function countAllReplies(node: CommentThreadDto): number {
  return node.replies.reduce(
    (sum, reply) => sum + 1 + countAllReplies(reply),
    0,
  )
}

export function CommentsTable({
  items,
  sortBy,
  sortDir,
  page,
  totalPages,
  totalCount,
  isLoading,
  onSortChange,
  onPageChange,
}: CommentsTableProps) {
  const [isCollapsed, setIsCollapsed] = useState(false)
  const effectiveTotalPages = Math.max(totalPages, 1)

  const renderSortIndicator = (field: CommentSortField) => {
    if (sortBy !== field) {
      return <span className="sort-indicator muted">↕</span>
    }

    return (
      <span className="sort-indicator">
        {sortDir === 'asc' ? '↑' : '↓'}
      </span>
    )
  }

  return (
    <section className="comments-section" aria-label="Список комментариев">
      <div className="comments-table-header">
        <span className="comments-table-title">Таблица комментариев</span>
        <button
          type="button"
          className="retry-button"
          aria-expanded={!isCollapsed}
          onClick={() => setIsCollapsed((collapsed) => !collapsed)}
        >
          {isCollapsed ? 'Развернуть' : 'Свернуть'}
        </button>
      </div>

      {!isCollapsed && (
        <div className="table-wrapper">
          <table className="comments-table">
            <thead>
              <tr>
                {SORTABLE_COLUMNS.map((col) => (
                  <th key={col.field} scope="col">
                    <button
                      type="button"
                      className={`sort-button ${sortBy === col.field ? 'active' : ''}`}
                      onClick={() => onSortChange(col.field)}
                      disabled={isLoading}
                    >
                      <span>{col.label}</span>
                      {renderSortIndicator(col.field)}
                    </button>
                  </th>
                ))}
                <th scope="col">Комментарий</th>
              </tr>
            </thead>

            <tbody>
              {items.length === 0 ? (
                <tr>
                  <td colSpan={4} className="empty-cell">
                    {isLoading
                      ? 'Загрузка комментариев...'
                      : 'Пока нет ни одного комментария.'}
                  </td>
                </tr>
              ) : (
                items.map((item) => {
                  const repliesCount = countAllReplies(item)
                  return (
                    <tr key={item.id}>
                      <td>
                        {item.homePage ? (
                          <a
                            href={item.homePage}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="author-link"
                          >
                            {item.userName}
                          </a>
                        ) : (
                          <strong>{item.userName}</strong>
                        )}
                      </td>
                      <td>{item.email}</td>
                      <td className="nowrap">
                        {formatCommentDate(item.createdAt)}
                      </td>
                      <td>
                        <div className="comment-preview-cell">
                          <a href={`#comment-${item.id}`} className="thread-jump-link">
                            {extractPlainTextPreview(item.sanitizedHtml)}
                          </a>
                          {repliesCount > 0 && (
                            <span className="replies-badge">
                              Ответов: {repliesCount}
                            </span>
                          )}
                        </div>
                      </td>
                    </tr>
                  )
                })
              )}
            </tbody>
          </table>
        </div>
      )}

      <div className="pagination-bar">
        <button
          type="button"
          className="page-button"
          disabled={isLoading || page <= 1}
          onClick={() => onPageChange(page - 1)}
        >
          ← Назад
        </button>

        <span className="pagination-info">
          Страница {page} из {effectiveTotalPages} • Всего корней: {totalCount}
        </span>

        <button
          type="button"
          className="page-button"
          disabled={isLoading || page >= effectiveTotalPages}
          onClick={() => onPageChange(page + 1)}
        >
          Вперёд →
        </button>
      </div>
    </section>
  )
}
