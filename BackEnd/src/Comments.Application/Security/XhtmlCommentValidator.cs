using System.Net;
using System.Text;
using System.Xml;

namespace Comments.Application.Security;

public sealed class XhtmlCommentValidator : IXhtmlCommentValidator
{
    private const string RootElementName = "root";
    private static readonly HashSet<string> AllowedTags = new(StringComparer.Ordinal)
    {
        "a",
        "code",
        "i",
        "strong"
    };

    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = false,
        IgnoreProcessingInstructions = false,
        IgnoreWhitespace = false,
        ConformanceLevel = ConformanceLevel.Document
    };

    public XhtmlValidationResult ValidateAndSanitize(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return XhtmlValidationResult.Failure("Comment text is required.");
        }

        var normalized = InputValidationPatterns.BareAmpersandRegex().Replace(rawText, "&amp;");
        var wrappedXml = $"<{RootElementName}>{normalized}</{RootElementName}>";
        var output = new StringBuilder(normalized.Length);

        try
        {
            using var stringReader = new StringReader(wrappedXml);
            using var reader = XmlReader.Create(stringReader, ReaderSettings);

            while (reader.Read())
            {
                var error = ProcessNode(reader, output);
                if (error is not null)
                {
                    return XhtmlValidationResult.Failure(error);
                }
            }
        }
        catch (XmlException ex)
        {
            return XhtmlValidationResult.Failure($"Invalid XHTML markup: {ex.Message}");
        }

        return XhtmlValidationResult.Success(output.ToString());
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

    private string? ProcessNode(XmlReader reader, StringBuilder output)
    {
        switch (reader.NodeType)
        {
            case XmlNodeType.Element:
                if (reader.Depth == 0 && reader.Name == RootElementName)
                {
                    return null;
                }

                return ProcessStartElement(reader, output);

            case XmlNodeType.EndElement:
                if (reader.Depth == 0 && reader.Name == RootElementName)
                {
                    return null;
                }

                output.Append("</").Append(reader.Name).Append('>');
                return null;

            case XmlNodeType.Text:
            case XmlNodeType.SignificantWhitespace:
            case XmlNodeType.Whitespace:
                output.Append(WebUtility.HtmlEncode(reader.Value));
                return null;

            case XmlNodeType.Comment:
            case XmlNodeType.CDATA:
            case XmlNodeType.ProcessingInstruction:
            case XmlNodeType.DocumentType:
            case XmlNodeType.EntityReference:
                return $"Disallowed XML construct: {reader.NodeType}.";

            default:
                return null;
        }
    }

    private string? ProcessStartElement(XmlReader reader, StringBuilder output)
    {
        var tagName = reader.Name;
        if (!AllowedTags.Contains(tagName))
        {
            return $"HTML tag '<{tagName}>' is not allowed. Allowed tags: <a>, <code>, <i>, <strong>.";
        }

        if (reader.IsEmptyElement)
        {
            return $"Self-closing tag '<{tagName}/>' is not allowed; use explicit closing tag '</{tagName}>'.";
        }

        if (tagName != "a")
        {
            if (reader.HasAttributes)
            {
                return $"Tag '<{tagName}>' cannot contain attributes.";
            }

            output.Append('<').Append(tagName).Append('>');
            return null;
        }

        return ProcessAnchorElement(reader, output);
    }

    private string? ProcessAnchorElement(XmlReader reader, StringBuilder output)
    {
        string? href = null;
        string? title = null;

        if (reader.MoveToFirstAttribute())
        {
            do
            {
                switch (reader.Name)
                {
                    case "href":
                        if (href is not null)
                        {
                            return "Duplicate 'href' attribute on <a> tag.";
                        }
                        href = reader.Value;
                        break;

                    case "title":
                        if (title is not null)
                        {
                            return "Duplicate 'title' attribute on <a> tag.";
                        }
                        title = reader.Value;
                        break;

                    default:
                        return $"Attribute '{reader.Name}' is not allowed on <a> tag. Only 'href' and 'title' are allowed.";
                }
            } while (reader.MoveToNextAttribute());

            reader.MoveToElement();
        }

        if (string.IsNullOrWhiteSpace(href) || !IsValidHttpUrl(href))
        {
            return "Tag <a> requires a valid 'href' attribute using http:// or https://.";
        }

        output.Append("<a href=\"").Append(WebUtility.HtmlEncode(href.Trim())).Append('"');
        if (!string.IsNullOrEmpty(title))
        {
            output.Append(" title=\"").Append(WebUtility.HtmlEncode(title)).Append('"');
        }
        output.Append('>');

        return null;
    }
}
