import {
  AttachmentDto,
  AttachmentType,
  CaptchaChallenge,
  CommentSearchHitDto,
  CommentSortField,
  CommentThreadDto,
  CreateCommentInput,
  FetchCommentsParams,
  FilterCommentsGraphQlParams,
  GraphQlExecutedQuery,
  PagedResult,
  PreviewResponse,
  ProblemDetailsResponse,
  SortDirection,
} from './types'

export class ApiRequestError extends Error {
  status: number
  fieldErrors: Record<string, string[]>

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
): Promise<PagedResult<CommentThreadDto>> {
  const query = new URLSearchParams({
    sortBy: params.sortBy ?? 'createdAt',
    sortDir: params.sortDir ?? 'desc',
    page: String(params.page ?? 1),
    pageSize: String(params.pageSize ?? 25),
  })

  return requestJson<PagedResult<CommentThreadDto>>(`/api/comments?${query}`)
}

export function fetchCaptcha(): Promise<CaptchaChallenge> {
  return requestJson<CaptchaChallenge>('/api/captcha', {
    cache: 'no-store',
  })
}

export function previewComment(text: string): Promise<PreviewResponse> {
  return requestJson<PreviewResponse>('/api/comments/preview', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ text }),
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

export async function fetchTextAttachment(url: string): Promise<string> {
  const response = await fetch(url)
  if (!response.ok) {
    throw await parseErrorResponse(response)
  }

  return response.text()
}

export function searchComments(
  query: string,
  limit = 20,
): Promise<CommentSearchHitDto[]> {
  const params = new URLSearchParams({
    q: query,
    limit: String(limit),
  })

  return requestJson<CommentSearchHitDto[]>(`/api/comments/search?${params}`)
}

const GRAPHQL_SORT_FIELD_MAP: Record<CommentSortField, string> = {
  createdAt: 'CREATED_AT',
  userName: 'USER_NAME',
  email: 'EMAIL',
}

const GRAPHQL_SORT_DIRECTION_MAP: Record<SortDirection, string> = {
  desc: 'DESC',
  asc: 'ASC',
}

export const FILTER_COMMENTS_GRAPHQL_QUERY = `query FilterComments(
  $userName: String
  $email: String
  $dateFrom: DateTime
  $dateTo: DateTime
  $sortBy: CommentSortField!
  $sortDir: SortDirection!
  $page: Int!
  $pageSize: Int!
) {
  filterComments(
    userName: $userName
    email: $email
    dateFrom: $dateFrom
    dateTo: $dateTo
    sortBy: $sortBy
    sortDir: $sortDir
    page: $page
    pageSize: $pageSize
  ) {
    page
    pageSize
    totalCount
    totalPages
    items {
      id
      parentId
      rootId
      userName
      email
      homePage
      sanitizedHtml
      depth
      createdAt
      attachment {
        id
        type
        originalFileName
        contentType
        sizeBytes
        width
        height
        url
      }
      replies {
        id
        parentId
        rootId
        userName
        email
        homePage
        sanitizedHtml
        depth
        createdAt
        attachment {
          id
          type
          originalFileName
          contentType
          sizeBytes
          width
          height
          url
        }
      }
    }
  }
}`

interface GraphQlAttachmentRaw {
  id: string
  type: string
  originalFileName: string
  contentType: string
  sizeBytes: number
  width: number | null
  height: number | null
  url: string
}

interface GraphQlCommentRaw {
  id: string
  parentId: string | null
  rootId: string | null
  userName: string
  email: string
  homePage: string | null
  sanitizedHtml: string
  depth: number
  createdAt: string
  attachment: GraphQlAttachmentRaw | null
  replies?: GraphQlCommentRaw[]
}

interface GraphQlResponse<TData> {
  data?: TData
  errors?: Array<{ message?: string }>
}

function normalizeGraphQlAttachmentType(type: string): AttachmentType {
  return type.toUpperCase() === 'IMAGE' ? 'Image' : 'Text'
}

function mapGraphQlAttachment(
  raw: GraphQlAttachmentRaw | null,
): AttachmentDto | null {
  if (!raw) {
    return null
  }

  return {
    id: raw.id,
    type: normalizeGraphQlAttachmentType(raw.type),
    originalFileName: raw.originalFileName,
    contentType: raw.contentType,
    sizeBytes: raw.sizeBytes,
    width: raw.width,
    height: raw.height,
    url: raw.url,
  }
}

function mapGraphQlComment(raw: GraphQlCommentRaw): CommentThreadDto {
  return {
    id: raw.id,
    parentId: raw.parentId,
    rootId: raw.rootId,
    userName: raw.userName,
    email: raw.email,
    homePage: raw.homePage,
    sanitizedHtml: raw.sanitizedHtml,
    depth: raw.depth,
    createdAt: raw.createdAt,
    attachment: mapGraphQlAttachment(raw.attachment),
    replies: (raw.replies ?? []).map(mapGraphQlComment),
  }
}

function toBoundaryIsoDate(dateValue: string | undefined, endOfDay: boolean): string | null {
  const trimmed = dateValue?.trim()
  if (!trimmed) {
    return null
  }

  const timeSuffix = endOfDay ? 'T23:59:59.999' : 'T00:00:00.000'
  const parsed = new Date(`${trimmed}${timeSuffix}`)
  if (Number.isNaN(parsed.getTime())) {
    return null
  }

  return parsed.toISOString()
}

async function executeGraphQl<TData>(
  query: string,
  variables: Record<string, unknown>,
): Promise<TData> {
  const response = await fetch('/graphql', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ query, variables }),
  })

  if (!response.ok) {
    throw await parseErrorResponse(response)
  }

  const payload = (await response.json()) as GraphQlResponse<TData>
  if (payload.errors && payload.errors.length > 0) {
    const firstMessage =
      payload.errors[0]?.message ?? 'GraphQL request failed'
    throw new ApiRequestError(response.status, firstMessage)
  }

  if (!payload.data) {
    throw new ApiRequestError(response.status, 'Empty GraphQL response')
  }

  return payload.data
}

export async function filterCommentsGraphQl(
  params: FilterCommentsGraphQlParams = {},
): Promise<{
  result: PagedResult<CommentThreadDto>
  executed: GraphQlExecutedQuery
}> {
  const variables: Record<string, unknown> = {
    userName: params.userName?.trim() || null,
    email: params.email?.trim() || null,
    dateFrom: toBoundaryIsoDate(params.dateFrom, false),
    dateTo: toBoundaryIsoDate(params.dateTo, true),
    sortBy: GRAPHQL_SORT_FIELD_MAP[params.sortBy ?? 'createdAt'],
    sortDir: GRAPHQL_SORT_DIRECTION_MAP[params.sortDir ?? 'desc'],
    page: params.page ?? 1,
    pageSize: params.pageSize ?? 25,
  }

  const data = await executeGraphQl<{
    filterComments: PagedResult<GraphQlCommentRaw>
  }>(FILTER_COMMENTS_GRAPHQL_QUERY, variables)

  return {
    result: {
      page: data.filterComments.page,
      pageSize: data.filterComments.pageSize,
      totalCount: data.filterComments.totalCount,
      totalPages: data.filterComments.totalPages,
      items: data.filterComments.items.map(mapGraphQlComment),
    },
    executed: {
      query: FILTER_COMMENTS_GRAPHQL_QUERY,
      variables,
    },
  }
}

export function fillCommentsDb(count = 25): Promise<{ added: number }> {
  return requestJson<{ added: number }>(`/api/comments/fill?count=${count}`, {
    method: 'POST',
  })
}

export async function deleteAllComments(): Promise<void> {
  const response = await fetch('/api/comments', {
    method: 'DELETE',
  })
  if (!response.ok) {
    throw await parseErrorResponse(response)
  }
}
