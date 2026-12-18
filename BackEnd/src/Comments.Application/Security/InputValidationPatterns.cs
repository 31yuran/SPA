using System.Text.RegularExpressions;

namespace Comments.Application.Security;

public static partial class InputValidationPatterns
{
    [GeneratedRegex(@"^[a-zA-Z0-9]+$", RegexOptions.CultureInvariant)]
    public static partial Regex UserNameRegex();

    [GeneratedRegex(@"&(?!amp;|lt;|gt;|quot;|apos;|#\d+;|#x[0-9a-fA-F]+;)", RegexOptions.CultureInvariant)]
    public static partial Regex BareAmpersandRegex();
}
