
namespace LocalAgent.Core;

public sealed record AgentToolCall(
    CommandType Type,
    int Id = 0,
    int DirId = 0,
    string? Text = null);
