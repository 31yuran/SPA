import { FormEvent, useEffect, useRef, useState } from 'react'
import {
  CommentFilterValues,
  CommentSortField,
  SortDirection,
} from '../api/types'

export interface FilterSubmitPayload {
  filter: CommentFilterValues
  sortBy: CommentSortField
  sortDir: SortDirection
  pageSize: number
}

interface CommentFilterPopoverProps {
  anchorRef: React.RefObject<HTMLDivElement | null>
  initialFilter: CommentFilterValues
  initialSortBy: CommentSortField
  initialSortDir: SortDirection
  initialPageSize: number
  onClose: () => void
  onApply: (payload: FilterSubmitPayload) => void
  onReset: () => void
}

const PAGE_SIZE_OPTIONS = [10, 25, 50, 100]

export function CommentFilterPopover({
  anchorRef,
  initialFilter,
  initialSortBy,
  initialSortDir,
  initialPageSize,
  onClose,
  onApply,
  onReset,
}: CommentFilterPopoverProps) {
  const [userName, setUserName] = useState(initialFilter.userName)
  const [email, setEmail] = useState(initialFilter.email)
  const [dateFrom, setDateFrom] = useState(initialFilter.dateFrom)
  const [dateTo, setDateTo] = useState(initialFilter.dateTo)
  const [sortBy, setSortBy] = useState<CommentSortField>(initialSortBy)
  const [sortDir, setSortDir] = useState<SortDirection>(initialSortDir)
  const [pageSize, setPageSize] = useState(initialPageSize)
  const [validationError, setValidationError] = useState<string | null>(null)

  const popoverRef = useRef<HTMLDivElement | null>(null)

  useEffect(() => {
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onClose()
      }
    }

    function handlePointerDown(event: MouseEvent) {
      const target = event.target as Node
      if (
        popoverRef.current &&
        !popoverRef.current.contains(target) &&
        (!anchorRef.current || !anchorRef.current.contains(target))
      ) {
        onClose()
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    document.addEventListener('mousedown', handlePointerDown)
    return () => {
      window.removeEventListener('keydown', handleKeyDown)
      document.removeEventListener('mousedown', handlePointerDown)
    }
  }, [onClose, anchorRef])

  function handleSubmit(event: FormEvent) {
    event.preventDefault()

    if (dateFrom && dateTo && dateFrom > dateTo) {
      setValidationError('Дата «с» не может быть больше даты «по».')
      return
    }

    setValidationError(null)
    onApply({
      filter: {
        userName: userName.trim(),
        email: email.trim(),
        dateFrom,
        dateTo,
      },
      sortBy,
      sortDir,
      pageSize,
    })
  }

  return (
    <div
      ref={popoverRef}
      className="filter-popover"
      role="dialog"
      aria-label="Фильтр комментариев через GraphQL"
    >
      <div className="filter-popover-header">
        <div>
          <strong className="filter-popover-title">Фильтр комментариев</strong>
          <span className="filter-popover-subtitle">
            GraphQL: query filterComments
          </span>
        </div>
        <button
          type="button"
          className="modal-close-button"
          onClick={onClose}
          aria-label="Закрыть фильтр"
        >
          ✕
        </button>
      </div>

      <form className="filter-popover-form" onSubmit={handleSubmit}>
        <div className="filter-popover-grid">
          <div className="form-field">
            <label htmlFor="filter-userName">Имя автора (userName)</label>
            <input
              id="filter-userName"
              type="text"
              value={userName}
              onChange={(e) => setUserName(e.target.value)}
              placeholder="Например, Alice"
            />
          </div>

          <div className="form-field">
            <label htmlFor="filter-email">E-mail (email)</label>
            <input
              id="filter-email"
              type="text"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="Например, @example.com"
            />
          </div>

          <div className="form-field">
            <label htmlFor="filter-dateFrom">Дата с (dateFrom)</label>
            <input
              id="filter-dateFrom"
              type="date"
              value={dateFrom}
              onChange={(e) => setDateFrom(e.target.value)}
            />
          </div>

          <div className="form-field">
            <label htmlFor="filter-dateTo">Дата по (dateTo)</label>
            <input
              id="filter-dateTo"
              type="date"
              value={dateTo}
              onChange={(e) => setDateTo(e.target.value)}
            />
          </div>

          <div className="form-field">
            <label htmlFor="filter-sortBy">Сортировка (sortBy)</label>
            <select
              id="filter-sortBy"
              value={sortBy}
              onChange={(e) => setSortBy(e.target.value as CommentSortField)}
            >
              <option value="createdAt">Дата</option>
              <option value="userName">User Name</option>
              <option value="email">E-mail</option>
            </select>
          </div>

          <div className="form-field">
            <label htmlFor="filter-sortDir">Направление (sortDir)</label>
            <select
              id="filter-sortDir"
              value={sortDir}
              onChange={(e) => setSortDir(e.target.value as SortDirection)}
            >
              <option value="desc">По убыванию (DESC)</option>
              <option value="asc">По возрастанию (ASC)</option>
            </select>
          </div>

          <div className="form-field">
            <label htmlFor="filter-pageSize">На странице (pageSize)</label>
            <select
              id="filter-pageSize"
              value={pageSize}
              onChange={(e) => setPageSize(Number(e.target.value))}
            >
              {PAGE_SIZE_OPTIONS.map((size) => (
                <option key={size} value={size}>
                  {size}
                </option>
              ))}
            </select>
          </div>
        </div>

        {validationError && (
          <p className="field-error" role="alert">
            {validationError}
          </p>
        )}

        <div className="filter-popover-actions">
          <button
            type="button"
            className="secondary-button"
            onClick={onReset}
          >
            Сбросить
          </button>
          <button type="submit" className="primary-button">
            Применить (GraphQL)
          </button>
        </div>
      </form>
    </div>
  )
}
