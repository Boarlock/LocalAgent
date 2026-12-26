using LocalAgent.StateMachine;
using System.Text;
using Machine = LocalAgent.StateMachine.StateMachine;

namespace LocalAgent.Core;

public record PhaseKey(EnumKey? State, EnumKey? SubState);

public sealed class ModelPrompts {

    public static bool PromptInit
        => ThinkingEnabled is not null &&
            _systemPrompt is not null;

    public static bool? ThinkingEnabled { get; set; }
    private static string? _systemPrompt;

    private static readonly Dictionary<PhaseKey, string> _phaseByType = [];
    private static readonly Dictionary<PhaseKey, string> _errorByType = [];

    private const string SystemRole = "system";
    private const string UserRole = "user";
    private const string AssistantRole = "assistant";
    private const string ToolRole = "tool";
    private const string ImStart = "<|im_start|>";
    private const string ImEnd = "<|im_end|>";

    public static void SetSystemPrompt(string prompt)
        => _systemPrompt = prompt;
    public static void SetPhasePrompt(PhaseKey key, string prompt)
        => _phaseByType[key] = prompt;
    public static void SetErrorPrompt(PhaseKey key, string prompt)
        => _errorByType[key] = prompt;

    public static string GenerateModelMessage(
        Machine machine,
        string userPrompt,
        bool errorRetry = false) {

        if (_systemPrompt == string.Empty)
            return string.Empty;

        var sb = new StringBuilder();
        var (phasePrompt, errorPrompt) = GetStatePrompt(machine);

        // System turn
        sb.Append(ImStart).Append(SystemRole).Append('\n');
        sb.Append(phasePrompt);
        sb.Append(ImEnd).Append('\n');

        // User turn
        sb.Append(ImStart).Append(UserRole).Append('\n');
        sb.Append((errorRetry) ? $"{userPrompt}\n{errorPrompt}" : userPrompt);
        sb.Append(ImEnd).Append('\n');

        // Assistant turn header (optionally prefill empty think block for Qwen 3/3.5 non-thinking)
        sb.Append(ImStart).Append(AssistantRole).Append('\n');

        sb.Append(ThinkingEnabled!.Value
                ? "<think>\n"
                : "<think>\n\n</think>\n\n");

        return sb.ToString();
    }

    private static (string, string) GetStatePrompt(Machine machine) {

        var (state, sub) = machine.GetActiveStates();

        if (state is null || sub is null)
            return (string.Empty, string.Empty);

        var key = new PhaseKey(state.Key, sub.Key);

        if (!_phaseByType.TryGetValue(key, out string? phasePrompt) ||
            !_errorByType.TryGetValue(key, out string? errorPrompt))
            return (string.Empty, string.Empty);

        return ($"{_systemPrompt}\n{phasePrompt}", errorPrompt);
    }
}
