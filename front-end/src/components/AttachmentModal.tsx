import { useEffect, useState } from 'react'
import { fetchTextAttachment } from '../api/commentsApi'
import type { AttachmentDto } from '../api/types'

interface AttachmentModalProps {
  attachment: AttachmentDto | null
  onClose: () => void
}

export function AttachmentModal({ attachment, onClose }: AttachmentModalProps) {
  const [loadedId, setLoadedId] = useState<string | null>(null)
  const [textContent, setTextContent] = useState('')
  const [textError, setTextError] = useState<string | null>(null)

  const isTextLoading =
    attachment?.type === 'Text' && loadedId !== attachment.id

  useEffect(() => {
    if (!attachment) {
      return
    }

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        onClose()
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [attachment, onClose])

  useEffect(() => {
    if (!attachment || attachment.type !== 'Text') {
      return
    }

    const controller = new AbortController()
    const currentId = attachment.id

    fetchTextAttachment(attachment.url, controller.signal)
      .then((content) => {
        setTextContent(content)
        setTextError(null)
        setLoadedId(currentId)
      })
      .catch((err: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        const message =
          err instanceof Error ? err.message : 'Не удалось загрузить файл'
        setTextError(message)
        setLoadedId(currentId)
      })

    return () => controller.abort()
  }, [attachment])

  if (!attachment) {
    return null
  }

  return (
    <div
      className="modal-backdrop"
      role="dialog"
      aria-modal="true"
      aria-label={attachment.originalFileName}
      onClick={(event) => {
        if (event.target === event.currentTarget) {
          onClose()
        }
      }}
    >
      <div className="modal-card">
        <header className="modal-header">
          <div className="modal-title-group">
            <strong className="modal-title">
              {attachment.originalFileName}
            </strong>
            <span className="modal-subtitle">
              {attachment.type === 'Image' &&
              attachment.width &&
              attachment.height
                ? `${attachment.width}×${attachment.height} px • ${Math.max(1, Math.round(attachment.sizeBytes / 1024))} KB`
                : `${Math.max(1, Math.round(attachment.sizeBytes / 1024))} KB`}
            </span>
          </div>
          <button
            type="button"
            className="modal-close-button"
            onClick={onClose}
            aria-label="Закрыть просмотр"
          >
            ✕
          </button>
        </header>

        <div className="modal-body">
          {attachment.type === 'Image' ? (
            <div className="lightbox-image-wrap">
              <img
                src={attachment.url}
                alt={attachment.originalFileName}
                className="lightbox-image"
              />
            </div>
          ) : isTextLoading ? (
            <p className="modal-status">Загрузка текста...</p>
          ) : textError ? (
            <p className="field-error">{textError}</p>
          ) : (
            <pre className="text-attachment-viewer">{textContent}</pre>
          )}
        </div>
      </div>
    </div>
  )
}
