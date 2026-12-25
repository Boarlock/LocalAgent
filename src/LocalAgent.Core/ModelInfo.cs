
namespace LocalAgent.Core;

public sealed record ModelProfile(
    uint ContextSize,    // Total tokens for prompt and output, passed to LoadModel
    bool ThinkOnDecide,  // Whether Deciding lets the model reason first
    int ManifestTokens,  // Most space the file tree may take
    int ReadTokens,      // Most space file contents may take
    int MaxRounds);      // Deciding turns before the task fails

public sealed record ModelEntry(
    string Id,          // Example: "qwen_35_2b_q4km"
    string FileName,
    Uri Url,            // Pinned to a commit
    long SizeBytes,
    string Sha256,
    ModelProfile Profile);
