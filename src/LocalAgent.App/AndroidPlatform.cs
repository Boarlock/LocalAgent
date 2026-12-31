
namespace LocalAgent.App;

public static class AndroidPlatform {

    public static MainActivity Activity
        => Platform.CurrentActivity as MainActivity
            ?? throw new AgentTaskException(OperationResult.MainActivityUnavailable);
}
