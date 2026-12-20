using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Comments.Infrastructure.DB.Repositories;

public class EfCommentRepository : ICommentRepository
{
    private readonly CommentsDbContext _dbContext;

    public EfCommentRepository(CommentsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<CommentDto>> GetPageAsync(
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var rootQuery = _dbContext.Comments
            .AsNoTracking()
            .Where(c => c.ParentId == null);

        var totalCount = await rootQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        if (totalCount == 0)
        {
            return new PagedResult<CommentDto>(Array.Empty<CommentDto>(), page, pageSize, 0, 0);
        }

        var orderedRoots = ApplySorting(rootQuery, sortBy, sortDir);

        var roots = await orderedRoots
            .Include(c => c.Author)
            .Include(c => c.Attachment)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        if (roots.Count == 0)
        {
            return new PagedResult<CommentDto>(Array.Empty<CommentDto>(), page, pageSize, totalCount, totalPages);
        }

        var rootIds = roots.Select(r => r.Id).ToList();

        var replies = await _dbContext.Comments
            .AsNoTracking()
            .Where(c => c.RootId != null && rootIds.Contains(c.RootId.Value))
            .Include(c => c.Author)
            .Include(c => c.Attachment)
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        var repliesByParent = replies
            .Where(r => r.ParentId.HasValue)
            .GroupBy(r => r.ParentId!.Value)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Comment>)g.ToList());

        var items = roots
            .Select(root => MapToThreadDto(root, repliesByParent))
            .ToList();

        return new PagedResult<CommentDto>(items, page, pageSize, totalCount, totalPages);
    }

    public Task<Comment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<Comment?> GetByIdWithAuthorAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Comments.AsNoTracking().Include(c => c.Author)
             .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task AddAsync(
        ClientIdentity author,
        Comment comment,
        CancellationToken cancellationToken = default)
    {
        _dbContext.ClientIdentities.Add(author);
        _dbContext.Comments.Add(comment);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<AttachmentDownloadDto?> GetAttachmentByIdAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default) =>
        _dbContext.Attachments
            .AsNoTracking()
            .Where(a => a.Id == attachmentId)
            .Select(a => new AttachmentDownloadDto(
                a.Id,
                a.OriginalFileName,
                a.StoredFileName,
                a.ContentType))
            .FirstOrDefaultAsync(cancellationToken);

    public static IOrderedQueryable<Comment> ApplySorting(
        IQueryable<Comment> query,
        CommentSortField sortBy,
        SortDirection sortDir) => (sortBy, sortDir) switch
    {
        (CommentSortField.UserName, SortDirection.Asc) =>
            query.OrderBy(c => c.Author.UserName).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
        (CommentSortField.UserName, SortDirection.Desc) =>
            query.OrderByDescending(c => c.Author.UserName).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
        (CommentSortField.Email, SortDirection.Asc) =>
            query.OrderBy(c => c.Author.Email).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
        (CommentSortField.Email, SortDirection.Desc) =>
            query.OrderByDescending(c => c.Author.Email).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
        (_, SortDirection.Asc) =>
            query.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
        _ =>
            query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
    };

    private static CommentDto MapToThreadDto(
        Comment comment,
        IReadOnlyDictionary<Guid, IReadOnlyList<Comment>> repliesByParent)
    {
        var childReplies = repliesByParent.TryGetValue(comment.Id, out var children)
            ? children.Select(child => MapToThreadDto(child, repliesByParent)).ToList()
            : new List<CommentDto>();

        var attachmentDto = comment.Attachment is null
            ? null
            : new AttachmentDto(
                comment.Attachment.Id,
                comment.Attachment.AttachmentType,
                comment.Attachment.OriginalFileName,
                comment.Attachment.ContentType,
                comment.Attachment.SizeBytes,
                comment.Attachment.Width,
                comment.Attachment.Height,
                $"/api/attachments/{comment.Attachment.Id}");

        return new CommentDto(
            comment.Id,
            comment.ParentId,
            comment.RootId,
            comment.Author.UserName,
            comment.Author.Email,
            comment.Author.HomePage,
            comment.SanitizedHtml,
            comment.Depth,
            comment.CreatedAt,
            attachmentDto,
            childReplies);
    }
}
