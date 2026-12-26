using System.Text;
using System.Text.RegularExpressions;

namespace LocalAgent.Core;

public partial class TextValidator {

    [GeneratedRegex(@"[\\/:*?""<>|\p{Cc}]")]
    private static partial Regex InvalidCharsRegex();

    [GeneratedRegex(@"<\|(?:im_start|im_end|im_sep|fim_suffix|ghissue|meta_sep|meta_start)\|>")]
    private static partial Regex InvalidPromptTokensRegex();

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
