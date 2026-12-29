
namespace LocalAgent.App;

public static class Guard {

    public static OperationResult Run(
        Func<OperationResult> work,
        bool rethrowAbort = false) {

        try { return work(); }
        catch (System.Exception ex) when (!(rethrowAbort && ExceptionExtensions.IsAbort(ex))) {

            return ex.GetOperationResult();
        }
    }

    public static async Task<OperationResult> RunAsync(
        Func<Task<OperationResult>> work,
        bool rethrowAbort = false) {

        try { return await work(); }
        catch (System.Exception ex) when (!(rethrowAbort && ExceptionExtensions.IsAbort(ex))) {

            return ex.GetOperationResult();
        }
    }
}

public static class Guard<T> {

    public static OperationOutcome<T> Run(
        Func<T> work,
        bool rethrowAbort = false) {

        try { return new(OperationResult.Ok, work()); }
        catch (System.Exception ex) when (!(rethrowAbort && ExceptionExtensions.IsAbort(ex))) {

            return new(ex.GetOperationResult(), default);
        }
    }

    public static async Task<OperationOutcome<T>> RunAsync(
        Func<Task<T>> work,
        bool rethrowAbort = false) {

        try { return new(OperationResult.Ok, await work()); }
        catch (System.Exception ex) when (!(rethrowAbort && ExceptionExtensions.IsAbort(ex))) {

            return new(ex.GetOperationResult(), default);
        }
    }
}
