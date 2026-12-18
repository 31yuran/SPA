import type {
  CaptchaChallenge,
  CommentSearchHitDto,
  CommentThreadDto,
  CreateCommentInput,
  FetchCommentsParams,
  PagedResult,
  PreviewResponse,
  ProblemDetailsResponse,
} from './types'

export class ApiRequestError extends Error {
  readonly status: number
  readonly fieldErrors: Record<string, string[]>

  constructor(
    status: number,
    message: string,
    fieldErrors: Record<string, string[]> = {},
  ) {
    super(message)
    this.name = 'ApiRequestError'
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

async function parseErrorResponse(response: Response): Promise<ApiRequestError> {
  try {
    const problem = (await response.json()) as ProblemDetailsResponse
    const fieldErrors = problem.errors ?? {}
    const firstFieldMessage = Object.values(fieldErrors).flat()[0]
    const message =
      firstFieldMessage ??
      problem.detail ??
      problem.title ??
      `Request failed with status ${response.status}`

    return new ApiRequestError(response.status, message, fieldErrors)
  } catch {
    return new ApiRequestError(
      response.status,
      `Request failed with status ${response.status}`,
    )
  }
}

async function requestJson<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, init)
  if (!response.ok) {
    throw await parseErrorResponse(response)
  }

  return (await response.json()) as T
}

export function fetchComments(
  params: FetchCommentsParams = {},
  signal?: AbortSignal,
): Promise<PagedResult<CommentThreadDto>> {
  const query = new URLSearchParams({
    sortBy: params.sortBy ?? 'createdAt',
    sortDir: params.sortDir ?? 'desc',
    page: String(params.page ?? 1),
    pageSize: String(params.pageSize ?? 25),
  })

  return requestJson<PagedResult<CommentThreadDto>>(`/api/comments?${query}`, {
    signal,
  })
}

export function fetchCaptcha(signal?: AbortSignal): Promise<CaptchaChallenge> {
  return requestJson<CaptchaChallenge>('/api/captcha', {
    cache: 'no-store',
    signal,
  })
}

export function previewComment(
  text: string,
  signal?: AbortSignal,
): Promise<PreviewResponse> {
  return requestJson<PreviewResponse>('/api/comments/preview', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ text }),
    signal,
  })
}

export function createComment(
  input: CreateCommentInput,
): Promise<CommentThreadDto> {
  const formData = new FormData()
  formData.append('userName', input.userName)
  formData.append('email', input.email)
  if (input.homePage) {
    formData.append('homePage', input.homePage)
  }
  formData.append('captchaId', input.captchaId)
  formData.append('captchaCode', input.captchaCode)
  formData.append('text', input.text)
  if (input.parentId) {
    formData.append('parentId', input.parentId)
  }
  if (input.attachment) {
    formData.append('attachment', input.attachment)
  }

  return requestJson<CommentThreadDto>('/api/comments', {
    method: 'POST',
    body: formData,
  })
}

export async function fetchTextAttachment(
  url: string,
  signal?: AbortSignal,
): Promise<string> {
  const response = await fetch(url, { signal })
  if (!response.ok) {
    throw await parseErrorResponse(response)
  }

  return response.text()
}

export function searchComments(
  query: string,
  limit = 20,
  signal?: AbortSignal,
): Promise<CommentSearchHitDto[]> {
  const params = new URLSearchParams({
    q: query,
    limit: String(limit),
  })

  return requestJson<CommentSearchHitDto[]>(`/api/comments/search?${params}`, {
    signal,
  })
}

