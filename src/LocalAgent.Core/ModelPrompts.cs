using System.Text;
using Machine = LocalAgent.StateMachine.StateMachine;

namespace LocalAgent.Core;

public sealed class ModelPrompts {

    private static string? _systemPrompt;
    private static readonly Dictionary<PhaseKey, PhasePrompt> _phaseByType = [];

    private const string SystemRole = "system";
    private const string UserRole = "user";
    private const string AssistantRole = "assistant";
    private const string ToolRole = "tool";
    private const string ImStart = "<|im_start|>";
    private const string ImEnd = "<|im_end|>";

    public static void SetSystemPrompt(string prompt)
        => _systemPrompt = prompt;
    public static void SetPhasePrompt(PhaseKey key, PhasePrompt prompt)
        => _phaseByType[key] = prompt;

    public static (string Prompt, string? Grammar) GenerateModelMessage(
        Machine machine,
        string prompt,
        bool enableThinking,
        bool errorRetry) {

        if (string.IsNullOrEmpty(_systemPrompt))
            throw new InvalidOperationException("Model prompt is not loaded");

        var sb = new StringBuilder();
        var phasePrompt = GetStatePrompt(machine);

        // System turn
        sb.Append(ImStart).Append(SystemRole).Append('\n');
        sb.Append(_systemPrompt).Append('\n').Append(phasePrompt.Phase.Trim());
        sb.Append(ImEnd).Append('\n');

        // User turn
        sb.Append(ImStart).Append(UserRole).Append('\n');
        sb.Append((errorRetry) ? $"{prompt}\n{phasePrompt.Error}" : prompt);
        sb.Append(ImEnd).Append('\n');

        // Assistant turn header (optionally prefill empty think block for Qwen 3/3.5 non-thinking)
        sb.Append(ImStart).Append(AssistantRole).Append('\n');

        sb.Append(enableThinking
                ? "<think>\n"
                : "<think>\n\n</think>\n\n");

        return (sb.ToString(), enableThinking ? null : phasePrompt.Grammar);
    }

    private static PhasePrompt GetStatePrompt(Machine machine) {

        var (state, sub) = machine.GetActiveStates();

        if (state is null || sub is null)
            throw new InvalidOperationException("Invalid state machine.");

        var key = new PhaseKey(state.Key, sub.Key);

        if (!_phaseByType.TryGetValue(key, out PhasePrompt? prompt))
            throw new InvalidOperationException("Phase prompt is not loaded.");

        return prompt;
    }
}
