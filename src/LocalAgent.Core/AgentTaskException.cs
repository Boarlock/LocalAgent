
namespace LocalAgent.Core;

public sealed class AgentTaskException(OperationResult result)
    : System.Exception(result.ToString()) {

    public OperationResult Result { get; } = result;
}
