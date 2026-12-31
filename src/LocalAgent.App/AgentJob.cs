
namespace LocalAgent.App;

// One unit of work, for model loads and agent tasks alike
public sealed class AgentJob(Func<CancellationToken, Task> work) {

    private readonly CancellationTokenSource _cts = new();
    private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task Completion
        => _done.Task;

    public void Cancel()
        => _cts.Cancel();

    // No need to convert to Guard or log, OnLoadModel and OnSubmitData handle those
    public async Task RunAsync() {

        try {

            await Task.Run(() => work(_cts.Token), _cts.Token);
            _done.TrySetResult();
        }
        catch (OperationCanceledException) { _done.TrySetCanceled(); }
        catch (Exception ex) { _done.TrySetException(ex); }
    }
}
