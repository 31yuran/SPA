export type CommentSortField = 'createdAt' | 'userName' | 'email'
export type SortDirection = 'desc' | 'asc'
export type AttachmentType = 'Image' | 'Text'

export interface AttachmentDto {
  id: string
  type: AttachmentType
  originalFileName: string
  contentType: string
  sizeBytes: number
  width: number | null
  height: number | null
  url: string
}

export interface CommentThreadDto {
  id: string
  parentId: string | null
  rootId: string | null
  userName: string
  email: string
  homePage: string | null
  sanitizedHtml: string
  depth: number
  createdAt: string
  attachment: AttachmentDto | null
  replies: CommentThreadDto[]
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface CaptchaChallenge {
  captchaId: string
  imageBase64: string
  expiresAtUtc: string
}

export interface PreviewResponse {
  sanitizedHtml: string
}

export interface CreateCommentInput {
  userName: string
  email: string
  homePage?: string
  captchaId: string
  captchaCode: string
  text: string
  parentId?: string | null
  attachment?: File | null
}

export interface FetchCommentsParams {
  sortBy?: CommentSortField
  sortDir?: SortDirection
  page?: number
  pageSize?: number
}

export interface ProblemDetailsResponse {
  title?: string
  detail?: string
  status?: number
  errors?: Record<string, string[]>
}

export interface CommentSearchHitDto {
  commentId: string
  parentId: string | null
  rootId: string | null
  userName: string
  email: string
  highlightedText: string
  createdAt: string
}

export interface CommentFilterValues {
  userName: string
  email: string
  dateFrom: string
  dateTo: string
}

export interface FilterCommentsGraphQlParams extends FetchCommentsParams {
  userName?: string
  email?: string
  dateFrom?: string
  dateTo?: string
}

export interface GraphQlExecutedQuery {
  query: string
  variables: Record<string, unknown>
}

