
namespace LocalAgent.Core;

public sealed record ModelProfile(
    uint ContextSize,    // Total tokens for prompt and output, passed to LoadModel
    bool ThinkOnDecide); // Whether Deciding lets the model reason first
