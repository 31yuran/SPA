import { useCallback, useEffect, useRef, useState } from 'react'
import type { ChangeEvent, FormEvent } from 'react'
import {
  ApiRequestError,
  createComment,
  fetchCaptcha,
  previewComment,
} from '../api/commentsApi'
import type { CaptchaChallenge, CommentThreadDto } from '../api/types'
import { sanitizeCommentHtml } from '../utils/sanitizeHtml'
import {
  isValidHttpUrl,
  validateAttachmentFile,
  validateCommentForm,
  validateCommentXhtmlClient,
} from '../utils/validateCommentForm'

interface CommentFormProps {
  replyTarget: CommentThreadDto | null
  onCancelReply: () => void
  onCommentCreated: (createdCommentId: string) => void
}

function escapeAttribute(value: string): string {
  return value
    .replace(/&/g, '&amp;')
    .replace(/"/g, '&quot;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
}

export function CommentForm({
  replyTarget,
  onCancelReply,
  onCommentCreated,
}: CommentFormProps) {
  const [userName, setUserName] = useState('')
  const [email, setEmail] = useState('')
  const [homePage, setHomePage] = useState('')
  const [captchaCode, setCaptchaCode] = useState('')
  const [text, setText] = useState('')
  const [attachment, setAttachment] = useState<File | null>(null)

  const [captcha, setCaptcha] = useState<CaptchaChallenge | null>(null)
  const [captchaReloadKey, setCaptchaReloadKey] = useState(0)
  const [settledCaptchaKey, setSettledCaptchaKey] = useState(-1)
  const captchaLoading = settledCaptchaKey !== captchaReloadKey

  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({})
  const [generalError, setGeneralError] = useState<string | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)

  const [previewHtml, setPreviewHtml] = useState<string | null>(null)
  const [isPreviewLoading, setIsPreviewLoading] = useState(false)

  const [isLinkDialogOpen, setIsLinkDialogOpen] = useState(false)
  const [linkUrl, setLinkUrl] = useState('https://')
  const [linkTitle, setLinkTitle] = useState('')
  const [linkError, setLinkError] = useState<string | null>(null)

  const textareaRef = useRef<HTMLTextAreaElement | null>(null)
  const fileInputRef = useRef<HTMLInputElement | null>(null)

  const refreshCaptcha = useCallback(() => {
    setCaptchaReloadKey((k) => k + 1)
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    const currentKey = captchaReloadKey

    fetchCaptcha(controller.signal)
      .then((challenge) => {
        setCaptcha(challenge)
        setSettledCaptchaKey(currentKey)
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setCaptcha(null)
          setSettledCaptchaKey(currentKey)
        }
      })

    return () => controller.abort()
  }, [captchaReloadKey])

  const wrapSelection = (openTag: string, closeTag: string, fallbackText = '') => {
    const textarea = textareaRef.current
    if (!textarea) {
      setText((prev) => `${prev}${openTag}${fallbackText}${closeTag}`)
      return
    }

    const start = textarea.selectionStart
    const end = textarea.selectionEnd
    const selected = text.slice(start, end) || fallbackText
    const nextValue =
      text.slice(0, start) + openTag + selected + closeTag + text.slice(end)

    setText(nextValue)
    setPreviewHtml(null)

    const cursorPosition = selected
      ? start + openTag.length + selected.length + closeTag.length
      : start + openTag.length

    requestAnimationFrame(() => {
      textarea.focus()
      textarea.setSelectionRange(cursorPosition, cursorPosition)
    })
  }

  const handleInsertLink = () => {
    if (!isValidHttpUrl(linkUrl)) {
      setLinkError('Укажите корректный URL (http:// или https://).')
      return
    }

    const safeHref = escapeAttribute(linkUrl.trim())
    const trimmedTitle = linkTitle.trim()
    const titleAttr = trimmedTitle
      ? ` title="${escapeAttribute(trimmedTitle)}"`
      : ''

    wrapSelection(`<a href="${safeHref}"${titleAttr}>`, '</a>', 'ссылка')
    setIsLinkDialogOpen(false)
    setLinkUrl('https://')
    setLinkTitle('')
    setLinkError(null)
  }

  const handlePreview = async () => {
    setGeneralError(null)
    const clientTextError = validateCommentXhtmlClient(text)
    if (clientTextError) {
      setFieldErrors((prev) => ({ ...prev, text: [clientTextError] }))
      setPreviewHtml(null)
      return
    }

    setIsPreviewLoading(true)
    try {
      const result = await previewComment(text)
      setFieldErrors((prev) => {
        const next = { ...prev }
        delete next.text
        return next
      })
      setPreviewHtml(sanitizeCommentHtml(result.sanitizedHtml))
    } catch (err: unknown) {
      if (err instanceof ApiRequestError) {
        setFieldErrors((prev) => ({ ...prev, ...err.fieldErrors }))
        if (Object.keys(err.fieldErrors).length === 0) {
          setGeneralError(err.message)
        }
      } else {
        setGeneralError('Не удалось выполнить предпросмотр.')
      }
      setPreviewHtml(null)
    } finally {
      setIsPreviewLoading(false)
    }
  }

  const handleFileChange = (event: ChangeEvent<HTMLInputElement>) => {
    const selected = event.target.files?.[0] ?? null
    setAttachment(selected)

    const error = validateAttachmentFile(selected)
    setFieldErrors((prev) => {
      const next = { ...prev }
      if (error) {
        next.attachment = [error]
      } else {
        delete next.attachment
      }
      return next
    })
  }

  const handleClearAttachment = () => {
    setAttachment(null)
    if (fileInputRef.current) {
      fileInputRef.current.value = ''
    }
    setFieldErrors((prev) => {
      const next = { ...prev }
      delete next.attachment
      return next
    })
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setGeneralError(null)

    const clientErrors = validateCommentForm({
      userName,
      email,
      homePage,
      captchaCode,
      text,
      attachment,
    })

    if (!captcha) {
      clientErrors.captchaCode = ['Загрузите CAPTCHA перед отправкой.']
    }

    if (Object.keys(clientErrors).length > 0) {
      setFieldErrors(clientErrors)
      return
    }

    setFieldErrors({})
    setIsSubmitting(true)

    try {
      const created = await createComment({
        userName: userName.trim(),
        email: email.trim(),
        homePage: homePage.trim() || undefined,
        captchaId: captcha!.captchaId,
        captchaCode: captchaCode.trim(),
        text,
        parentId: replyTarget?.id ?? null,
        attachment,
      })

      setText('')
      setCaptchaCode('')
      setAttachment(null)
      if (fileInputRef.current) {
        fileInputRef.current.value = ''
      }
      setPreviewHtml(null)
      setIsLinkDialogOpen(false)
      onCancelReply()
      onCommentCreated(created.id)
      refreshCaptcha()
    } catch (err: unknown) {
      if (err instanceof ApiRequestError) {
        setFieldErrors(err.fieldErrors)
        if (Object.keys(err.fieldErrors).length === 0) {
          setGeneralError(err.message)
        }
      } else {
        setGeneralError('Ошибка отправки комментария.')
      }

      setCaptchaCode('')
      refreshCaptcha()
    } finally {
      setIsSubmitting(false)
    }
  }

  const renderFieldError = (field: string) => {
    const errors = fieldErrors[field]
    if (!errors || errors.length === 0) {
      return null
    }
    return <span className="field-error">{errors[0]}</span>
  }

  return (
    <section id="comment-form-section" className="form-card" aria-label="Добавить комментарий">
      <div className="form-card-header">
        <h2 className="section-title">
          {replyTarget ? `Ответ пользователю ${replyTarget.userName}` : 'Оставить комментарий'}
        </h2>
        {replyTarget && (
          <button
            type="button"
            className="retry-button"
            onClick={onCancelReply}
          >
            Отменить ответ
          </button>
        )}
      </div>

      {generalError && (
        <div className="error-banner" role="alert">
          <span>{generalError}</span>
        </div>
      )}

      <form onSubmit={handleSubmit} noValidate className="comment-form">
        <div className="form-grid">
          <div className="form-field">
            <label htmlFor="userName">User Name *</label>
            <input
              id="userName"
              type="text"
              value={userName}
              onChange={(e) => setUserName(e.target.value)}
              placeholder="Латиница и цифры"
              maxLength={100}
              required
            />
            {renderFieldError('userName')}
          </div>

          <div className="form-field">
            <label htmlFor="email">E-mail *</label>
            <input
              id="email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="name@example.com"
              maxLength={255}
              required
            />
            {renderFieldError('email')}
          </div>

          <div className="form-field">
            <label htmlFor="homePage">Home page</label>
            <input
              id="homePage"
              type="url"
              value={homePage}
              onChange={(e) => setHomePage(e.target.value)}
              placeholder="https://example.com"
              maxLength={500}
            />
            {renderFieldError('homePage')}
          </div>
        </div>

        <div className="form-field">
          <label htmlFor="commentText">Текст сообщения *</label>

          <div className="tag-toolbar" role="toolbar" aria-label="Панель HTML-тегов">
            <button
              type="button"
              className="tag-button"
              onClick={() => wrapSelection('<i>', '</i>')}
              title="Курсив <i>"
            >
              [i]
            </button>
            <button
              type="button"
              className="tag-button"
              onClick={() => wrapSelection('<strong>', '</strong>')}
              title="Жирный <strong>"
            >
              [strong]
            </button>
            <button
              type="button"
              className="tag-button"
              onClick={() => wrapSelection('<code>', '</code>')}
              title="Код <code>"
            >
              [code]
            </button>
            <button
              type="button"
              className={`tag-button ${isLinkDialogOpen ? 'active' : ''}`}
              onClick={() => {
                setIsLinkDialogOpen((prev) => !prev)
                setLinkError(null)
              }}
              title="Ссылка <a href='' title=''>"
            >
              [a]
            </button>
          </div>

          {isLinkDialogOpen && (
            <div className="link-popover">
              <input
                type="url"
                value={linkUrl}
                onChange={(e) => setLinkUrl(e.target.value)}
                placeholder="https://example.com"
                aria-label="URL ссылки"
              />
              <input
                type="text"
                value={linkTitle}
                onChange={(e) => setLinkTitle(e.target.value)}
                placeholder="title (необязательно)"
                aria-label="Title ссылки"
              />
              <button
                type="button"
                className="retry-button"
                onClick={handleInsertLink}
              >
                Вставить
              </button>
              <button
                type="button"
                className="retry-button"
                onClick={() => {
                  setIsLinkDialogOpen(false)
                  setLinkError(null)
                }}
              >
                Отмена
              </button>
              {linkError && <span className="field-error">{linkError}</span>}
            </div>
          )}

          <textarea
            id="commentText"
            ref={textareaRef}
            rows={5}
            value={text}
            onChange={(e) => {
              setText(e.target.value)
              setPreviewHtml(null)
            }}
            placeholder="Поддерживаются теги: <a>, <code>, <i>, <strong> (валидный XHTML)"
            required
          />
          {renderFieldError('text')}
        </div>

        {previewHtml !== null && (
          <div className="preview-box" aria-live="polite">
            <div className="preview-title">Предпросмотр</div>
            <div
              className="comment-body"
              dangerouslySetInnerHTML={{ __html: previewHtml }}
            />
          </div>
        )}

        <div className="form-field">
          <label htmlFor="commentAttachment">
            Файл (картинка JPG/PNG/GIF или .txt до 100 KB)
          </label>
          <div className="file-input-row">
            <input
              id="commentAttachment"
              ref={fileInputRef}
              type="file"
              accept=".jpg,.jpeg,.png,.gif,.txt"
              onChange={handleFileChange}
            />
            {attachment && (
              <button
                type="button"
                className="retry-button"
                onClick={handleClearAttachment}
              >
                Убрать ({Math.max(1, Math.round(attachment.size / 1024))} KB)
              </button>
            )}
          </div>
          {renderFieldError('attachment')}
        </div>

        <div className="captcha-row">
          <div className="captcha-image-box">
            {captcha ? (
              <img
                src={captcha.imageBase64}
                alt="CAPTCHA"
                width={180}
                height={60}
              />
            ) : (
              <span className="captcha-placeholder">
                {captchaLoading ? 'Загрузка...' : 'Нет капчи'}
              </span>
            )}
            <button
              type="button"
              className="retry-button"
              disabled={captchaLoading}
              onClick={refreshCaptcha}
            >
              Обновить
            </button>
          </div>

          <div className="form-field captcha-input-field">
            <label htmlFor="captchaCode">CAPTCHA *</label>
            <input
              id="captchaCode"
              type="text"
              value={captchaCode}
              onChange={(e) => setCaptchaCode(e.target.value)}
              placeholder="Введите символы с картинки"
              autoComplete="off"
              required
            />
            {renderFieldError('captchaCode')}
          </div>
        </div>

        <div className="form-actions">
          <button
            type="button"
            className="secondary-button"
            disabled={isPreviewLoading || isSubmitting}
            onClick={() => void handlePreview()}
          >
            {isPreviewLoading ? 'Проверка...' : 'Предпросмотр'}
          </button>

          <button
            type="submit"
            className="primary-button"
            disabled={isSubmitting}
          >
            {isSubmitting ? 'Отправка...' : 'Отправить комментарий'}
          </button>
        </div>
      </form>
    </section>
  )
}
