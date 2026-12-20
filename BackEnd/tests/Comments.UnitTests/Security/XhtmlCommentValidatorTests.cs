using Comments.Application.Security;

namespace Comments.UnitTests.Security;

public class XhtmlCommentValidatorTests
{
    private readonly XhtmlCommentValidator _validator = new();

    [Fact]
    public void ValidateAndSanitize_AllowsNestedPermittedTagsAndEncodesBareAmpersand()
    {
        var input = "Q&A: <strong>Hello <i>world</i></strong> & <code>var x = 1;</code>";

        var result = _validator.ValidateAndSanitize(input);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.Equal("Q&amp;A: <strong>Hello <i>world</i></strong> &amp; <code>var x = 1;</code>", result.SanitizedHtml);
    }

    [Fact]
    public void ValidateAndSanitize_PreservesWhitespaceBetweenAdjacentTags()
    {
        var input = "<strong>Hello</strong> <i>world</i>";

        var result = _validator.ValidateAndSanitize(input);

        Assert.True(result.IsValid);
        Assert.Equal("<strong>Hello</strong> <i>world</i>", result.SanitizedHtml);
    }

    [Fact]
    public void ValidateAndSanitize_AllowsAnchorWithHttpHrefAndOptionalTitle()
    {
        var withTitle = "<a href=\"https://example.com?a=1&b=2\" title=\"Docs\">Read more</a>";
        var withoutTitle = "<a href=\"http://example.com\">Site</a>";

        var r1 = _validator.ValidateAndSanitize(withTitle);
        var r2 = _validator.ValidateAndSanitize(withoutTitle);

        Assert.True(r1.IsValid);
        Assert.Equal("<a href=\"https://example.com?a=1&amp;b=2\" title=\"Docs\">Read more</a>", r1.SanitizedHtml);
        Assert.True(r2.IsValid);
        Assert.Equal("<a href=\"http://example.com\">Site</a>", r2.SanitizedHtml);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<i>unclosed")]
    [InlineData("<strong><i>crossed</strong></i>")]
    [InlineData("<i/>")]
    [InlineData("<a href=\"https://example.com\"/>")]
    public void ValidateAndSanitize_RejectsInvalidXhtmlAndSelfClosingTags(string input)
    {
        var result = _validator.ValidateAndSanitize(input);

        Assert.False(result.IsValid);
        Assert.Null(result.SanitizedHtml);
        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=\"x\" onerror=\"alert(1)\"></img>")]
    [InlineData("<STRONG>uppercase</STRONG>")]
    [InlineData("<i onclick=\"alert(1)\">hi</i>")]
    [InlineData("<a href=\"https://example.com\" target=\"_blank\">link</a>")]
    [InlineData("<a title=\"missing href\">link</a>")]
    [InlineData("<a href=\"javascript:alert(1)\">xss</a>")]
    [InlineData("<a href=\"java&#x09;script:alert(1)\">xss</a>")]
    [InlineData("<a href=\"data:text/html,hi\">xss</a>")]
    [InlineData("<!-- hidden -->hello")]
    [InlineData("<![CDATA[<script>]]>")]
    [InlineData("<!DOCTYPE foo [<!ENTITY xxe \"test\">]><i>&xxe;</i>")]
    public void ValidateAndSanitize_BlocksXssXxeAndDisallowedConstructs(string input)
    {
        var result = _validator.ValidateAndSanitize(input);

        Assert.False(result.IsValid);
        Assert.Null(result.SanitizedHtml);
        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://localhost:5000/test", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("ftp://example.com", false)]
    [InlineData("data:text/plain,hello", false)]
    [InlineData("not-a-url", false)]
    [InlineData("", false)]
    public void IsValidHttpUrl_AllowsOnlyHttpAndHttps(string url, bool expected)
    {
        Assert.Equal(expected, _validator.IsValidHttpUrl(url));
    }

    [Theory]
    [InlineData("User123", true)]
    [InlineData("Rum8", true)]
    [InlineData("User_8", false)]
    [InlineData("User 8", false)]
    [InlineData("Иван", false)]
    [InlineData("", false)]
    public void UserNameRegex_AllowsOnlyLatinLettersAndDigits(string userName, bool expected)
    {
        Assert.Equal(expected, InputValidationPatterns.UserNameRegex.IsMatch(userName));
    }
}
