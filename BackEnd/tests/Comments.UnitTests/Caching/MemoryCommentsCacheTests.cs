using Comments.Application.Comments.Contracts;
using Comments.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.UnitTests.Caching
{
    public class MemoryCommentsCacheTests
    {
        [Fact]
        public async Task GetOrCreateAsync_ReturnsCachedValue_OnRepeatedCall()
        {
            using var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var cache = new MemoryCommentsCache(memoryCache);
            var factoryCalls = 0;

            var first = await cache.GetOrCreateAsync(
                CommentSortField.CreatedAt,
                SortDirection.Desc,
                page: 1,
                pageSize: 25,
                _ =>
                {
                    factoryCalls++;
                    return Task.FromResult(CreatePage(page: 1));
                });

            var second = await cache.GetOrCreateAsync(
                CommentSortField.CreatedAt,
                SortDirection.Desc,
                page: 1,
                pageSize: 25,
                _ =>
                {
                    factoryCalls++;
                    return Task.FromResult(CreatePage(page: 1));
                });

            Assert.Equal(1, factoryCalls);
            Assert.Same(first, second);
        }

        [Fact]
        public async Task GetOrCreateAsync_UsesSeparateKeys_ForDifferentParameters()
        {
            using var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var cache = new MemoryCommentsCache(memoryCache);
            var factoryCalls = 0;

            await cache.GetOrCreateAsync(
                CommentSortField.CreatedAt,
                SortDirection.Desc,
                page: 1,
                pageSize: 25,
                _ =>
                {
                    factoryCalls++;
                    return Task.FromResult(CreatePage(page: 1));
                });

            await cache.GetOrCreateAsync(
                CommentSortField.CreatedAt,
                SortDirection.Desc,
                page: 2,
                pageSize: 25,
                _ =>
                {
                    factoryCalls++;
                    return Task.FromResult(CreatePage(page: 2));
                });

            Assert.Equal(2, factoryCalls);
        }

        [Fact]
        public async Task Invalidate_ForcesFactoryCall_OnNextRequest()
        {
            using var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var cache = new MemoryCommentsCache(memoryCache);
            var factoryCalls = 0;

            await cache.GetOrCreateAsync(
                CommentSortField.CreatedAt,
                SortDirection.Desc,
                page: 1,
                pageSize: 25,
                _ =>
                {
                    factoryCalls++;
                    return Task.FromResult(CreatePage(page: 1));
                });

            cache.UpdateVersion();

            await cache.GetOrCreateAsync(
                CommentSortField.CreatedAt,
                SortDirection.Desc,
                page: 1,
                pageSize: 25,
                _ =>
                {
                    factoryCalls++;
                    return Task.FromResult(CreatePage(page: 1));
                });

            Assert.Equal(2, factoryCalls);
        }

        private static PagedResult<CommentDto> CreatePage(int page) => new()
        {
            Items = Array.Empty<CommentDto>(),
            Page = page,
            PageSize = 25,
            TotalCount = 0,
            TotalPages = 0
        };
    }
}
