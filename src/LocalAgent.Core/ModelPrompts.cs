using System.Text;

namespace LocalAgent.Core;

public sealed class ModelPrompts {

    private static string? _systemPrompt;
    private static readonly Dictionary<StatesEnum, PhasePrompt> _phaseByType = [];

    // Any text, then the closing tag and at most two newlines
    private const string ThinkGrammar = "think ::= ([^<] | \"<\" [^/] | \"</\" [^t])* \"</think>\" (\"\\n\" \"\\n\"?)?\n";

    private const string SystemRole = "system";
    private const string UserRole = "user";
    private const string AssistantRole = "assistant";

    private const string ImStart = "<|im_start|>";
    private const string ImEnd = "<|im_end|>";

    public static void SetSystemPrompt(string prompt)
        => _systemPrompt = prompt;
    public static void SetPhasePrompt(StatesEnum key, PhasePrompt prompt)
        => _phaseByType[key] = prompt;

    public static (string Prompt, string? Grammar) GenerateModelMessage(
        StatesEnum state,
        string prompt,
        bool enableThinking,
        string? thinkContinuation = null) {

        if (string.IsNullOrEmpty(_systemPrompt))
            throw new AgentTaskException(OperationResult.NotLoaded);

        var sb = new StringBuilder();
        var phasePrompt = _phaseByType[state];

        // System turn
        sb.Append(ImStart).Append(SystemRole).Append('\n');
        sb.Append(_systemPrompt.Trim()).Append("\n\n").Append(phasePrompt.Phase.Trim());
        sb.Append(ImEnd).Append('\n');

        // User turn
        sb.Append(ImStart).Append(UserRole).Append('\n');
        sb.Append(prompt.Trim());
        sb.Append(ImEnd).Append('\n');

        // Assistant turn
        sb.Append(ImStart).Append(AssistantRole).Append('\n');

        if (thinkContinuation != null)
            sb.Append("<think>\n").Append(thinkContinuation);
        else {

            sb.Append(enableThinking
                ? "<think>\n"
                : "<think>\n\n</think>\n\n");
        }

        string? grammar = phasePrompt.Grammar;

        if (enableThinking && grammar is not null)
            grammar = "root ::= think body\n" + ThinkGrammar + grammar.Replace("root ::=", "body ::=");

        return (sb.ToString(), grammar);
    }
}
