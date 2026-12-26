
namespace LocalAgent.Core;

public sealed record ModelEntry(
    string Id,          // Example: "qwen_35_2b_q4km"
    string FileName,
    Uri Url,            // Pinned to a commit
    long SizeBytes,
    string Sha256,
    ModelProfile Profile);
