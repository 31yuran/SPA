using System.Text.RegularExpressions;

namespace Comments.Application.Security;

public static class InputValidationPatterns
{
    public static readonly Regex UserNameRegex = new(
        @"^[a-zA-Z0-9]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static readonly Regex BareAmpersandRegex = new(
        @"&(?!amp;|lt;|gt;|quot;|apos;|#\d+;|#x[0-9a-fA-F]+;)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
}
