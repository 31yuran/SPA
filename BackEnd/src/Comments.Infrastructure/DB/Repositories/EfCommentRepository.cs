using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Comments.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace Comments.Infrastructure.DB.Repositories;

public class EfCommentRepository : ICommentRepository
{
    private readonly CommentsDbContext _dbContext;

    public EfCommentRepository(CommentsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<PagedResult<CommentDto>> GetPageAsync(
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var rootQuery = _dbContext.Comments
            .AsNoTracking()
            .Where(c => c.ParentId == null);

        return BuildPagedThreadsAsync(rootQuery, sortBy, sortDir, page, pageSize, cancellationToken);
    }

    public Task<PagedResult<CommentDto>> GetFilteredPageAsync(
        CommentFilter filter,
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var rootQuery = _dbContext.Comments
            .AsNoTracking()
            .Where(c => c.ParentId == null);

        if (!string.IsNullOrWhiteSpace(filter.UserName))
        {
            var userNameTerm = filter.UserName.Trim().ToLower();
            rootQuery = rootQuery.Where(c => c.Author.UserName.ToLower().Contains(userNameTerm));
        }

        if (!string.IsNullOrWhiteSpace(filter.Email))
        {
            var emailTerm = filter.Email.Trim().ToLower();
            rootQuery = rootQuery.Where(c => c.Author.Email.ToLower().Contains(emailTerm));
        }

        if (filter.DateFrom.HasValue)
        {
            var fromUtc = filter.DateFrom.Value.UtcDateTime;
            rootQuery = rootQuery.Where(c => c.CreatedAt >= fromUtc);
        }

        if (filter.DateTo.HasValue)
        {
            var toUtc = filter.DateTo.Value.UtcDateTime;
            rootQuery = rootQuery.Where(c => c.CreatedAt <= toUtc);
        }

        return BuildPagedThreadsAsync(rootQuery, sortBy, sortDir, page, pageSize, cancellationToken);
    }

    private async Task<PagedResult<CommentDto>> BuildPagedThreadsAsync(
        IQueryable<Comment> rootQuery,
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var totalCount = await rootQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);

        if (totalCount == 0)
        {
            return new PagedResult<CommentDto>
            {
                Items = Array.Empty<CommentDto>(),
                Page = page,
                PageSize = pageSize,
                TotalCount = 0,
                TotalPages = 0
            };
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
            return new PagedResult<CommentDto>
            {
                Items = Array.Empty<CommentDto>(),
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages
            };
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

        return new PagedResult<CommentDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }

    public Task<Comment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task AddAsync(
        ClientIdentity author,
        Comment comment,
        CancellationToken cancellationToken = default)
    {
        _dbContext.ClientIdentities.Add(author);
        _dbContext.Comments.Add(comment);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task AddRangeAsync(
        IEnumerable<ClientIdentity> authors,
        IEnumerable<Comment> comments,
        CancellationToken cancellationToken = default)
    {
        _dbContext.ClientIdentities.AddRange(authors);
        _dbContext.Comments.AddRange(comments);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> DeleteAllAsync(CancellationToken cancellationToken = default)
    {
        var storedFileNames = await _dbContext.Attachments
            .AsNoTracking()
            .Select(a => a.StoredFileName)
            .ToListAsync(cancellationToken);

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        await _dbContext.Attachments.ExecuteDeleteAsync(cancellationToken);
        await _dbContext.Comments.ExecuteDeleteAsync(cancellationToken);
        await _dbContext.ClientIdentities.ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return storedFileNames;
    }

    public Task<AttachmentDownloadDto?> GetAttachmentByIdAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Attachments
               .AsNoTracking()
               .Where(a => a.Id == attachmentId)
               .Select(a => new AttachmentDownloadDto
               {
                   Id = a.Id,
                   OriginalFileName = a.OriginalFileName,
                   StoredFileName = a.StoredFileName,
                   ContentType = a.ContentType
               })
               .FirstOrDefaultAsync(cancellationToken);
    }

    private IOrderedQueryable<Comment> ApplySorting(
        IQueryable<Comment> query,
        CommentSortField sortBy,
        SortDirection sortDir)
    {
        var isAsc = sortDir == SortDirection.Asc;
        IOrderedQueryable<Comment> ordered;

        switch (sortBy)
        {
            case CommentSortField.UserName:
                ordered = isAsc
                    ? query.OrderBy(c => c.Author.UserName)
                    : query.OrderByDescending(c => c.Author.UserName);
                break;

            case CommentSortField.Email:
                ordered = isAsc 
                    ? query.OrderBy(c => c.Author.Email) 
                    : query.OrderByDescending(c => c.Author.Email);
                break;

            default:
                return isAsc
                    ? query.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
                    : query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id);
        }

        return ordered.ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id);
    }

    private static CommentDto MapToThreadDto(
        Comment comment,
        IReadOnlyDictionary<Guid, IReadOnlyList<Comment>> repliesByParent)
    {
        IReadOnlyList<CommentDto> childReplies = Array.Empty<CommentDto>();
        if (repliesByParent.TryGetValue(comment.Id, out var children))
        {
            childReplies = children.Select(child => MapToThreadDto(child, repliesByParent)).ToList();
        }

        var attachmentDto = comment.Attachment is null
            ? null
            : new AttachmentDto
            {
                Id = comment.Attachment.Id,
                Type = comment.Attachment.AttachmentType,
                OriginalFileName = comment.Attachment.OriginalFileName,
                ContentType = comment.Attachment.ContentType,
                SizeBytes = comment.Attachment.SizeBytes,
                Width = comment.Attachment.Width,
                Height = comment.Attachment.Height,
                Url = $"/api/attachments/{comment.Attachment.Id}"
            };

        return new CommentDto
        {
            Id = comment.Id,
            ParentId = comment.ParentId,
            RootId = comment.RootId,
            UserName = comment.Author.UserName,
            Email = comment.Author.Email,
            HomePage = comment.Author.HomePage,
            SanitizedHtml = comment.SanitizedHtml,
            Depth = comment.Depth,
            CreatedAt = comment.CreatedAt,
            Attachment = attachmentDto,
            Replies = childReplies
        };
    }
}
