using System.Xml;
using System.Xml.Linq;

namespace Comments.Application.Security;

public interface IXhtmlCommentValidator
{
    XhtmlValidationResult ValidateAndSanitize(string rawText);
    bool IsValidHttpUrl(string url);
}

public class XhtmlCommentValidator : IXhtmlCommentValidator
{
    private static readonly HashSet<string> AllowedTags = new(StringComparer.Ordinal)
    {
        "a",
        "code",
        "i",
        "strong"
    };

    public XhtmlValidationResult ValidateAndSanitize(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return XhtmlValidationResult.Failure("Comment text is required.");
        }

        var normalized = InputValidationPatterns.BareAmpersandRegex.Replace(rawText, "&amp;");

        XDocument doc;
        try
        {
            doc = XDocument.Parse($"<root>{normalized}</root>", LoadOptions.PreserveWhitespace);
        }
        catch (XmlException ex)
        {
            return XhtmlValidationResult.Failure($"Invalid XHTML markup: {ex.Message}");
        }

        var error = ValidateRootNodes(doc.Root!);
        if (error is not null)
        {
            return XhtmlValidationResult.Failure(error);
        }

        var sanitizedHtml = string.Concat(
            doc.Root!.Nodes().Select(node => node.ToString(SaveOptions.DisableFormatting)));

        return XhtmlValidationResult.Success(sanitizedHtml);
    }

    public bool IsValidHttpUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        var trimmed = url.Trim();
        if (trimmed.Any(char.IsControl))
        {
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrWhiteSpace(uri.Host);
    }

    private string? ValidateRootNodes(XElement root)
    {
        foreach (var node in root.DescendantNodes())
        {
            if (node is XComment or XCData or XProcessingInstruction or XDocumentType)
            {
                return $"Disallowed XML construct: {node.NodeType}.";
            }

            if (node is not XElement element)
            {
                continue;
            }

            var error = ValidateElement(element);
            if (error is not null)
            {
                return error;
            }
        }

        return null;
    }

    private string? ValidateElement(XElement element)
    {
        var tagName = element.Name.LocalName;
        if (!string.IsNullOrEmpty(element.Name.NamespaceName) || !AllowedTags.Contains(tagName))
        {
            return $"HTML tag '<{element.Name}>' is not allowed. Allowed tags: <a>, <code>, <i>, <strong>.";
        }

        if (element.IsEmpty)
        {
            return $"Self-closing tag '<{tagName}/>' is not allowed; use explicit closing tag '</{tagName}>'.";
        }

        if (tagName != "a")
        {
            return element.HasAttributes
                ? $"Tag '<{tagName}>' cannot contain attributes."
                : null;
        }

        return ValidateAnchorAttributes(element);
    }

    private string? ValidateAnchorAttributes(XElement anchor)
    {
        foreach (var attr in anchor.Attributes())
        {
            if (attr.Name.LocalName is not ("href" or "title") || !string.IsNullOrEmpty(attr.Name.NamespaceName))
            {
                return $"Attribute '{attr.Name}' is not allowed on <a> tag. Only 'href' and 'title' are allowed.";
            }
        }

        var href = anchor.Attribute("href");
        if (href is null || string.IsNullOrWhiteSpace(href.Value) || !IsValidHttpUrl(href.Value))
        {
            return "Tag <a> requires a valid 'href' attribute using http:// or https://.";
        }

        href.Value = href.Value.Trim();

        var title = anchor.Attribute("title");
        if (title is not null && string.IsNullOrEmpty(title.Value))
        {
            title.Remove();
        }

        return null;
    }
}
