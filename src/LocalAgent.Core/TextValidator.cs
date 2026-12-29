using System.Text;
using System.Text.RegularExpressions;

namespace LocalAgent.Core;

public partial class TextValidator {

    public const int MaxPromptBytes = 2000;

    // About 500 English tokens, fits 2B budget by about 200ish tokens

    [GeneratedRegex(@"[\\/:*?""<>|\p{Cc}]")]
    private static partial Regex InvalidPathCharsRegex();

    [GeneratedRegex(@"<\|[a-z0-9_]+\|>")]
    private static partial Regex InvalidPromptTokensRegex();

    [GeneratedRegex(@"^=== [a-z]+ ===", RegexOptions.Multiline)]
    private static partial Regex PromptSectionSeperator();

    public static bool IsValidDocumentName(string input)
        => !string.IsNullOrWhiteSpace(input)
            && input is not ("." or "..")
            && Encoding.UTF8.GetByteCount(input) <= 255
            && !InvalidPathCharsRegex().IsMatch(input);

    public static bool IsValidPrompt(string input)
        => !string.IsNullOrWhiteSpace(input)
            && Encoding.UTF8.GetByteCount(input) <= MaxPromptBytes
            && !InvalidPromptTokensRegex().IsMatch(input);

    public static string[] SeperatedPrompts(string input) {

        var matches = PromptSectionSeperator().Matches(input);
        List<string> prompts = [];

        for (int i = 0; i < matches.Count; i++) {

            Match match = matches[i];
            int begin = match.Index + match.Length;

            int end = (i == matches.Count - 1)
                ? input.Length
                : matches[i + 1].Index;

            prompts.Add(input[begin..end].Trim());
        }

        return [.. prompts];
    }
}
