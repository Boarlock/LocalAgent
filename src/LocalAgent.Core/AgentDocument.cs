
namespace LocalAgent.Core;

public record AgentDocument<TUri>(
    int Id,
    int RootId,
    TUri? ParentDocument,
    TUri? Document,
    string Name,
    string Type,
    string Extension,
    long Size,
    string Path,
    OperationResult Result)
    where TUri : class;
