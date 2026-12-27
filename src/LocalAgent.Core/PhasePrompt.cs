
namespace LocalAgent.Core;

public sealed record PhasePrompt(
    string Phase,
    string Error,
    string? Grammar);
