using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.Logging;

namespace Comments.Infrastructure.Search;

public class CommentSearchService : ICommentSearchService
{
    private const string IndexName = "comments";
    private static readonly Regex HtmlTagRegex = new("<[^>]+>", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly HttpClient _httpClient;
    private readonly ILogger<CommentSearchService> _logger;

    public CommentSearchService(HttpClient httpClient, ILogger<CommentSearchService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task IndexAsync( Guid commentId, Guid? parentId, Guid? rootId, string userName,
        string email, string sanitizedHtml, DateTime createdAt, CancellationToken cancellationToken = default)
    {
        var plainText = StripHtml(sanitizedHtml);
        var document = new
        {
            commentId,parentId, rootId, userName, email, text = plainText, createdAt
        };

        using var response = await _httpClient.PutAsJsonAsync(
            $"/{IndexName}/_doc/{commentId:D}", document, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Elasticsearch indexing returned {StatusCode} for comment {CommentId}.",
                response.StatusCode,
                commentId);
        }

        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<CommentSearchHitDto>> SearchAsync( string query, int limit = 20, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<CommentSearchHitDto>();
        }

        var searchRequest = new
        {
            size = Math.Clamp(limit, 1, 50),
            query = new
            {
                multi_match = new
                {
                    query = query.Trim(),
                    fields = new[] { "text^2", "userName", "email" },
                    fuzziness = "AUTO"
                }
            },
            highlight = new
            {
                pre_tags = new[] { "<mark>" },
                post_tags = new[] { "</mark>" },
                fields = new
                {
                    text = new { fragment_size = 180, number_of_fragments = 1 }
                }
            }
        };

        using var response = await _httpClient.PostAsJsonAsync( $"/{IndexName}/_search", searchRequest, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return Array.Empty<CommentSearchHitDto>();
        }

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!json.RootElement.TryGetProperty("hits", out var hitsRoot) ||
            !hitsRoot.TryGetProperty("hits", out var hitsArray))
        {
            return Array.Empty<CommentSearchHitDto>();
        }

        var results = new List<CommentSearchHitDto>();
        foreach (var hit in hitsArray.EnumerateArray())
        {
            if (!hit.TryGetProperty("_source", out var source))
            {
                continue;
            }

            var commentId = source.GetProperty("commentId").GetGuid();
            var parentId = source.TryGetProperty("parentId", out var p) && p.ValueKind == JsonValueKind.String
                ? p.GetGuid()
                : (Guid?)null;
            var rootId = source.TryGetProperty("rootId", out var r) && r.ValueKind == JsonValueKind.String
                ? r.GetGuid()
                : (Guid?)null;
            var userName = source.GetProperty("userName").GetString() ?? string.Empty;
            var email = source.GetProperty("email").GetString() ?? string.Empty;
            var rawText = source.GetProperty("text").GetString() ?? string.Empty;
            var createdAt = source.GetProperty("createdAt").GetDateTime();

            var highlightedText = WebUtility.HtmlEncode(rawText);
            if (hit.TryGetProperty("highlight", out var highlight) &&
                highlight.TryGetProperty("text", out var fragments) &&
                fragments.GetArrayLength() > 0)
            {
                highlightedText = fragments[0].GetString() ?? highlightedText;
            }

            results.Add(new CommentSearchHitDto
            {
                CommentId = commentId,
                ParentId = parentId,
                RootId = rootId,
                UserName = userName,
                Email = email,
                HighlightedText = highlightedText,
                CreatedAt = createdAt
            });
        }

        return results;
    }

    public async Task DeleteAllAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.DeleteAsync($"/{IndexName}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Elasticsearch index deletion returned {StatusCode}.", response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
    }

    private static string StripHtml(string sanitizedHtml)
    {
        var withoutTags = HtmlTagRegex.Replace(sanitizedHtml, " ");
        var decoded = WebUtility.HtmlDecode(withoutTags);
        return WhitespaceRegex.Replace(decoded, " ").Trim();
    }
}
