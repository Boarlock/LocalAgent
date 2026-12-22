
namespace LocalAgent.Core;

public record AgentDocument(
    int Id,
    int RootId,
    Uri? ParentDocument, // null for roots; parent's Document URI for children
    Uri? Document,       // this item's own document URI (null if unresolved)
    string Name,
    string Type,
    string Extension,
    long Size,
    string Path,
    OperationResult Result);
