import DOMPurify from 'dompurify'

let hookRegistered = false

function ensureAnchorHook() {
  if (hookRegistered) {
    return
  }

  DOMPurify.addHook('afterSanitizeAttributes', (node) => {
    if (node.tagName === 'A') {
      node.setAttribute('target', '_blank')
      node.setAttribute('rel', 'noopener noreferrer')
    }
  })

  hookRegistered = true
}

export function sanitizeCommentHtml(html: string): string {
  ensureAnchorHook()

  return DOMPurify.sanitize(html, {
    ALLOWED_TAGS: ['a', 'code', 'i', 'strong'],
    ALLOWED_ATTR: ['href', 'title', 'target', 'rel'],
    ALLOWED_URI_REGEXP: /^https?:\/\//i,
  })
}

export function sanitizeSearchHighlight(html: string): string {
  return DOMPurify.sanitize(html, {
    ALLOWED_TAGS: ['mark'],
    ALLOWED_ATTR: [],
  })
}
