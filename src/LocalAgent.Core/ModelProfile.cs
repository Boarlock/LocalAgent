
namespace LocalAgent.Core;

public sealed record ModelProfile(
    uint ContextSize,    // 2B: 4K. 9B: 8K-16K
    bool ThinkOnDecide,  // 9B planning happens here (grammar must allow the think block)
    int ManifestTokens,  // over budget: send roots only and offer a `list` call
    int ReadTokens,      // trim with ModelLoader.SpanTokens
    int MaxRounds);
