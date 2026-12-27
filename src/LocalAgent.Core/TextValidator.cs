using System.Text;
using System.Text.RegularExpressions;

namespace LocalAgent.Core;

public partial class TextValidator {

    public const int MaxPromptBytes = 2000;

    // About 500 English tokens, fits 2B budget by about 200ish tokens

    [GeneratedRegex(@"[\\/:*?""<>|\p{Cc}]")]
    private static partial Regex InvalidCharsRegex();

    [GeneratedRegex(@"<\|[a-z0-9_]+\|>")]
    private static partial Regex InvalidPromptTokensRegex();

    [GeneratedRegex(@"^=== (\w+) ===$", RegexOptions.Multiline)]
    public static partial Regex PromptSectionRegex();

    public static bool IsValidFileName(string input)
        => !string.IsNullOrWhiteSpace(input)
            && input is not ("." or "..")
            && Encoding.UTF8.GetByteCount(input) <= 255
            && !InvalidCharsRegex().IsMatch(input);

    public static bool IsValidPrompt(string input)
        => !string.IsNullOrWhiteSpace(input)
            && Encoding.UTF8.GetByteCount(input) <= MaxPromptBytes
            && !InvalidPromptTokensRegex().IsMatch(input);
}
