using Comments.Domain.Enums;

namespace Comments.Api.GraphQL.Types;

public sealed record AttachmentGraphType(
    Guid Id,
    AttachmentType AttachmentType,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    int? Width,
    int? Height,
    string DownloadUrl);
