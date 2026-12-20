using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Comments.Domain.Entities;
using Comments.Infrastructure.Queue;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.UnitTests.Queue
{
    public class CommentPostProcessWorkerTests
    {
        [Fact]
        public async Task ExecuteAsync_NotifiesParentAuthor_AndSkipsSelfReply()
        {
            var parentAuthor = new ClientIdentity
            {
                UserName = "ParentUser",
                Email = "parent@example.com",
                IpAddress = "127.0.0.1",
                UserAgent = "UA"
            };
            var parentComment = new Comment
            {
                AuthorId = parentAuthor.Id,
                Author = parentAuthor,
                RawText = "Hello",
                SanitizedHtml = "Hello",
                Depth = 0
            };

            var notifier = new RecordingParentReplyNotifier();
            var repository = new StubCommentRepository(parentComment);
            var queue = new ChannelCommentPostProcessQueue();

            var services = new ServiceCollection();
            services.AddScoped<ICommentRepository>(_ => repository);
            services.AddScoped<IParentReplyNotifier>(_ => notifier);
            await using var provider = services.BuildServiceProvider();

            using var worker = new CommentPostProcessWorker(
                queue,
                provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<CommentPostProcessWorker>.Instance);

            await worker.StartAsync(CancellationToken.None);

            await queue.EnqueueAsync(new CommentPostProcessJob(Guid.NewGuid(), parentComment.Id, "Self", "PARENT@example.com"));
            var replyId = Guid.NewGuid();
            await queue.EnqueueAsync(new CommentPostProcessJob(replyId, parentComment.Id, "OtherUser", "other@example.com"));

            queue.Complete();
            await worker.ExecuteTask!;
            await worker.StopAsync(CancellationToken.None);

            var sent = Assert.Single(notifier.Notifications);
            Assert.Equal(replyId, sent.CommentId);
            Assert.Equal(parentComment.Id, sent.ParentCommentId);
            Assert.Equal("parent@example.com", sent.ParentAuthorEmail);
            Assert.Equal("OtherUser", sent.ReplyAuthorUserName);
        }

        [Fact]
        public async Task ExecuteAsync_ContinuesProcessing_WhenJobThrows()
        {
            var parentAuthor = new ClientIdentity
            {
                UserName = "ParentUser",
                Email = "parent@example.com",
                IpAddress = "127.0.0.1",
                UserAgent = "UA"
            };
            var parentComment = new Comment
            {
                AuthorId = parentAuthor.Id,
                Author = parentAuthor,
                RawText = "Hello",
                SanitizedHtml = "Hello",
                Depth = 0
            };

            var notifier = new RecordingParentReplyNotifier { ThrowOnFirstCall = true };
            var repository = new StubCommentRepository(parentComment);
            var queue = new ChannelCommentPostProcessQueue();

            var services = new ServiceCollection();
            services.AddScoped<ICommentRepository>(_ => repository);
            services.AddScoped<IParentReplyNotifier>(_ => notifier);
            await using var provider = services.BuildServiceProvider();

            using var worker = new CommentPostProcessWorker(
                queue,
                provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<CommentPostProcessWorker>.Instance);

            await worker.StartAsync(CancellationToken.None);

            await queue.EnqueueAsync(new CommentPostProcessJob(Guid.NewGuid(), parentComment.Id, "First", "first@example.com"));
            var secondReplyId = Guid.NewGuid();
            await queue.EnqueueAsync(new CommentPostProcessJob(secondReplyId, parentComment.Id, "Second", "second@example.com"));

            queue.Complete();
            await worker.ExecuteTask!;
            await worker.StopAsync(CancellationToken.None);

            var sent = Assert.Single(notifier.Notifications);
            Assert.Equal(secondReplyId, sent.CommentId);
        }

        private sealed class RecordingParentReplyNotifier : IParentReplyNotifier
        {
            private int _calls;
            public bool ThrowOnFirstCall { get; init; }
            public List<ParentReplyNotification> Notifications { get; } = new();

            public Task NotifyAsync(ParentReplyNotification notification, CancellationToken cancellationToken = default)
            {
                if (ThrowOnFirstCall && Interlocked.Increment(ref _calls) == 1)
                {
                    throw new InvalidOperationException("Simulated failure.");
                }

                Notifications.Add(notification);
                return Task.CompletedTask;
            }
        }

        private sealed class StubCommentRepository : ICommentRepository
        {
            private readonly Comment _parentComment;

            public StubCommentRepository(Comment parentComment)
            {
                _parentComment = parentComment;
            }

            public Task<Comment?> GetByIdWithAuthorAsync(Guid id, CancellationToken cancellationToken = default) =>
                Task.FromResult(id == _parentComment.Id ? _parentComment : null);

            public Task<PagedResult<CommentDto>> GetPageAsync(CommentSortField sortBy, SortDirection sortDir, int page, int pageSize, CancellationToken cancellationToken = default) =>
                throw new NotImplementedException();

            public Task<Comment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
                throw new NotImplementedException();

            public Task AddAsync(ClientIdentity author, Comment comment, CancellationToken cancellationToken = default) =>
                throw new NotImplementedException();

            public Task<AttachmentDownloadDto?> GetAttachmentByIdAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
                throw new NotImplementedException();
        }
    }
}
