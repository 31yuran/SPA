using Comments.Domain.Enums;

namespace Comments.Application.Comments.Contracts;

public record AttachmentDto(
    Guid Id,
    AttachmentType Type,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    int? Width,
    int? Height,
    string Url);
