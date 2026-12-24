using LocalAgent.StateMachine;
using System.Text;
using Machine = LocalAgent.StateMachine.StateMachine;

namespace LocalAgent.Core;

public record PromptType(EnumKey? State, EnumKey? SubState);

public sealed class ModelPrompts {

    private static string? _systemPrompt;
    private static readonly Dictionary<PromptType, string> _promptByType = [];

    private const string SystemRole = "system";
    private const string UserRole = "user";
    private const string AssistantRole = "assistant";
    private const string ToolRole = "tool";
    private const string ImStart = "<|im_start|>";
    private const string ImEnd = "<|im_end|>";

    public static void SetSystemPrompt(string prompt)
        => _systemPrompt = prompt;
    public static void SetPhasePrompt(PromptType key, string prompt)
        => _promptByType[key] = prompt;

    public static string GenerateModelMessage(
        Machine machine,
        string userPrompt,
        bool enableThinking = false) {

        if (_systemPrompt is null)
            return string.Empty;

        var sb = new StringBuilder();

        // System turn
        sb.Append(ImStart).Append(SystemRole).Append('\n');
        sb.Append(GetPrompt(machine));
        sb.Append(ImEnd).Append('\n');

        // User turn
        sb.Append(ImStart).Append(UserRole).Append('\n');
        sb.Append(userPrompt);
        sb.Append(ImEnd).Append('\n');

        // Assistant turn header (optionally prefill empty think block for Qwen 3/3.5 non-thinking)
        sb.Append(ImStart).Append(AssistantRole).Append('\n');

        if (!enableThinking)
            sb.Append("<think>\n\n</think>\n");

        return sb.ToString();
    }

    private static string GetPrompt(Machine machine) {

        var (state, sub) = machine.GetActiveStates();

        if (state is null || sub is null)
            return _systemPrompt!;

        var key = new PromptType(state.Key, sub.Key);

        if (!_promptByType.TryGetValue(key, out string? phasePrompt) || string.IsNullOrWhiteSpace(phasePrompt))
            return _systemPrompt!;

        return $"{_systemPrompt}\n\n{phasePrompt}";
    }
}
