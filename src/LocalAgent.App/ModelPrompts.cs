using LocalAgent.StateMachine;

namespace LocalAgent.App;

public record PromptType(EnumKey? State, EnumKey? SubState);

public sealed class ModelPrompts {

    private string systemPrompt = null!;
    private Dictionary<PromptType, string> promptByType = [];

    public void InitSystemPrompt(string prompt)
        => systemPrompt = prompt;

    public string GetPrompt(Machine machine) {

        var (state, sub) = machine.GetActiveStates();

        if (state is null)
            return systemPrompt;

        if (sub is not null &&
        promptByType.TryGetValue(new(state.Key, sub.Key), out string? exact))
            return systemPrompt + exact;

        return systemPrompt;
    }
}
