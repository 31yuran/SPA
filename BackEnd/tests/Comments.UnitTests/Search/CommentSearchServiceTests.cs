using System.Net;
using System.Text;
using Comments.Infrastructure.Search;
using Microsoft.Extensions.Logging.Abstractions;

namespace Comments.UnitTests.Search;

public class CommentSearchServiceTests
{
    [Fact]
    public async Task IndexAsync_StripsHtmlAndSendsPutToElasticDocEndpoint()
    {
        string? capturedPath = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async req =>
        {
            capturedPath = req.RequestUri?.AbsolutePath;
            capturedBody = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Created);
        });

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9200") };
        var service = new CommentSearchService(client, NullLogger<CommentSearchService>.Instance);

        var id = Guid.CreateVersion7();
        await service.IndexAsync(id, null, null, "Alice", "alice@example.com", "<strong>Hello</strong> &amp; world", DateTime.UtcNow);

        Assert.Equal($"/comments/_doc/{id:D}", capturedPath);
        Assert.NotNull(capturedBody);
        Assert.Contains("\"text\":\"Hello \\u0026 world\"", capturedBody);
        Assert.DoesNotContain("<strong>", capturedBody);
    }

    [Fact]
    public async Task IndexAsync_ThrowsHttpRequestException_WhenElasticsearchReturns503()
    {
        var handler = new StubHttpMessageHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9200") };
        var service = new CommentSearchService(client, NullLogger<CommentSearchService>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.IndexAsync(Guid.CreateVersion7(), null, null, "Alice", "alice@example.com", "Hello", DateTime.UtcNow));
    }

    [Fact]
    public async Task IndexAsync_ThrowsHttpRequestException_WhenElasticsearchIsUnreachable()
    {
        var handler = new StubHttpMessageHandler(_ =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("Connection refused")));

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9200") };
        var service = new CommentSearchService(client, NullLogger<CommentSearchService>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.IndexAsync(Guid.CreateVersion7(), null, null, "Alice", "alice@example.com", "Hello", DateTime.UtcNow));
    }

    [Fact]
    public async Task SearchAsync_ParsesHitsAndHighlight()
    {
        var commentId = Guid.CreateVersion7();
        var responseJson = $$"""
        {
          "hits": {
            "hits": [
              {
                "_source": {
                  "commentId": "{{commentId:D}}",
                  "parentId": null,
                  "rootId": null,
                  "userName": "Alice",
                  "email": "alice@example.com",
                  "text": "Hello Elasticsearch world",
                  "createdAt": "2026-12-18T12:00:00Z"
                },
                "highlight": {
                  "text": [ "Hello <mark>Elasticsearch</mark> world" ]
                }
              }
            ]
          }
        }
        """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
        }));

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9200") };
        var service = new CommentSearchService(client, NullLogger<CommentSearchService>.Instance);

        var hits = await service.SearchAsync("Elasticsearch");

        var hit = Assert.Single(hits);
        Assert.Equal(commentId, hit.CommentId);
        Assert.Equal("Alice", hit.UserName);
        Assert.Equal("Hello <mark>Elasticsearch</mark> world", hit.HighlightedText);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _responder(request);
    }
}
