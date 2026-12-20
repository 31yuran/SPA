export interface CommentFormFields {
  userName: string
  email: string
  homePage: string
  captchaCode: string
  text: string
  attachment?: File | null
}

const MAX_IMAGE_BYTES = 5 * 1024 * 1024
const MAX_TEXT_BYTES = 100 * 1024
const ALLOWED_IMAGE_EXTENSIONS = ['.jpg', '.jpeg', '.png', '.gif']

const USER_NAME_REGEX = /^[a-zA-Z0-9]+$/
const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

export function isValidHttpUrl(value: string): boolean {
  try {
    const url = new URL(value.trim())
    return url.protocol === 'http:' || url.protocol === 'https:'
  } catch {
    return false
  }
}

export function validateAttachmentFile(file: File | null | undefined): string | null {
  if (!file) {
    return null
  }

  const dotIndex = file.name.lastIndexOf('.')
  const ext = dotIndex >= 0 ? file.name.slice(dotIndex).toLowerCase() : ''

  if (ext === '.txt') {
    if (file.size <= 0 || file.size > MAX_TEXT_BYTES) {
      return 'Текстовый файл (.txt) не должен превышать 100 KB.'
    }
    return null
  }

  if (ALLOWED_IMAGE_EXTENSIONS.includes(ext)) {
    if (file.size <= 0 || file.size > MAX_IMAGE_BYTES) {
      return 'Размер изображения не должен превышать 5 MB.'
    }
    return null
  }

  return 'Допустимы только картинки (JPG, PNG, GIF) или текстовый файл (TXT).'
}

export function validateCommentForm(
  fields: CommentFormFields,
): Record<string, string[]> {
  const errors: Record<string, string[]> = {}

  const trimmedName = fields.userName.trim()
  if (!trimmedName) {
    errors.userName = ['Укажите User Name.']
  } else if (!USER_NAME_REGEX.test(trimmedName)) {
    errors.userName = ['User Name может содержать только латинские буквы и цифры.']
  } else if (trimmedName.length > 100) {
    errors.userName = ['User Name не должен превышать 100 символов.']
  }

  const trimmedEmail = fields.email.trim()
  if (!trimmedEmail) {
    errors.email = ['Укажите E-mail.']
  } else if (!EMAIL_REGEX.test(trimmedEmail) || trimmedEmail.length > 255) {
    errors.email = ['Некорректный формат E-mail.']
  }

  const trimmedHomePage = fields.homePage.trim()
  if (trimmedHomePage && (!isValidHttpUrl(trimmedHomePage) || trimmedHomePage.length > 500)) {
    errors.homePage = ['Home page должен начинаться с http:// или https://.']
  }

  if (!fields.captchaCode.trim()) {
    errors.captchaCode = ['Введите код с картинки.']
  }

  if (!fields.text.trim()) {
    errors.text = ['Введите текст комментария.']
  }

  const attachmentError = validateAttachmentFile(fields.attachment)
  if (attachmentError) {
    errors.attachment = [attachmentError]
  }

  return errors
}
