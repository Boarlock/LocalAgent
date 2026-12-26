
namespace LocalAgent.Core;

public readonly record struct OperationOutcome<T>(OperationResult Result, T? Value);
