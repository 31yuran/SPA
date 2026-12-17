import type { AttachmentDto, CommentThreadDto } from '../api/types'
import { formatCommentDate } from '../utils/formatDate'
import { sanitizeCommentHtml } from '../utils/sanitizeHtml'

interface CommentNodeProps {
  comment: CommentThreadDto
  activeReplyId: string | null
  onReply: (comment: CommentThreadDto) => void
  onOpenAttachment: (attachment: AttachmentDto) => void
}

const AVATAR_COLORS = [
  '#2563eb',
  '#7c3aed',
  '#059669',
  '#d97706',
  '#dc2626',
  '#0891b2',
]

function getAvatarColor(name: string): string {
  let hash = 0
  for (let i = 0; i < name.length; i += 1) {
    hash = (hash * 31 + name.charCodeAt(i)) | 0
  }
  return AVATAR_COLORS[Math.abs(hash) % AVATAR_COLORS.length]
}

function getInitials(name: string): string {
  const trimmed = name.trim()
  if (!trimmed) {
    return '?'
  }
  return trimmed.slice(0, 2).toUpperCase()
}

export function CommentNode({
  comment,
  activeReplyId,
  onReply,
  onOpenAttachment,
}: CommentNodeProps) {
  const isReplyingHere = activeReplyId === comment.id
  const safeHtml = sanitizeCommentHtml(comment.sanitizedHtml)
  const isNested = comment.depth > 0

  return (
    <article
      id={`comment-${comment.id}`}
      className={`comment-node ${isNested ? 'nested' : ''} ${isReplyingHere ? 'reply-target' : ''}`}
    >
      <header className="comment-header">
        <div
          className="comment-avatar"
          style={{ backgroundColor: getAvatarColor(comment.userName) }}
          aria-hidden="true"
        >
          {getInitials(comment.userName)}
        </div>

        <div className="comment-meta">
          {comment.homePage ? (
            <a
              href={comment.homePage}
              target="_blank"
              rel="noopener noreferrer"
              className="author-link"
            >
              {comment.userName}
            </a>
          ) : (
            <strong className="comment-author">{comment.userName}</strong>
          )}
          <span className="comment-date">
            {formatCommentDate(comment.createdAt)}
          </span>
        </div>

        <button
          type="button"
          className={`reply-button ${isReplyingHere ? 'active' : ''}`}
          onClick={() => onReply(comment)}
        >
          {isReplyingHere ? 'Отвечаете сюда' : 'Ответить'}
        </button>
      </header>

      <div
        className="comment-body"
        dangerouslySetInnerHTML={{ __html: safeHtml }}
      />

      {comment.attachment && (
        <div className="comment-attachment-block">
          {comment.attachment.type === 'Image' ? (
            <button
              type="button"
              className="attachment-thumb-button"
              onClick={() => onOpenAttachment(comment.attachment!)}
              title="Открыть изображение"
            >
              <img
                src={comment.attachment.url}
                alt={comment.attachment.originalFileName}
                className="attachment-thumb"
              />
              <span className="attachment-caption">
                {comment.attachment.originalFileName}
              </span>
            </button>
          ) : (
            <button
              type="button"
              className="attachment-file-button"
              onClick={() => onOpenAttachment(comment.attachment!)}
              title="Открыть текстовый файл"
            >
              <span>📄 {comment.attachment.originalFileName}</span>
              <span className="attachment-size">
                {Math.max(1, Math.round(comment.attachment.sizeBytes / 1024))} KB
              </span>
            </button>
          )}
        </div>
      )}

      {comment.replies.length > 0 && (
        <div className="comment-replies">
          {comment.replies.map((reply) => (
            <CommentNode
              key={reply.id}
              comment={reply}
              activeReplyId={activeReplyId}
              onReply={onReply}
              onOpenAttachment={onOpenAttachment}
            />
          ))}
        </div>
      )}
    </article>
  )
}
