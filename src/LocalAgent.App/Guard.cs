
namespace LocalAgent.App;

public static class Guard {

    public static OperationResult Run(
        Func<OperationResult> work,
        Action<OperationResult>? endWork = null) {

        var result = OperationResult.GeneralFailure;

        try {

            return result = work();
        }
        catch (System.Exception ex) when (!ExceptionExtensions.IsAbort(ex)) {

            return result = ex.GetOperationResult();
        }
        catch (System.Exception ex) {

            result = ex.GetOperationResult(); // aborts only
            throw;
        }
        finally { endWork?.Invoke(result); }
    }

    public static async Task<OperationResult> RunAsync(
        Func<Task<OperationResult>> work,
        Action<OperationResult>? endWork = null) {

        var result = OperationResult.GeneralFailure;

        try {

            return result = await work();
        }
        catch (System.Exception ex) when (!ExceptionExtensions.IsAbort(ex)) {

            return result = ex.GetOperationResult();
        }
        catch (System.Exception ex) {

            result = ex.GetOperationResult(); // aborts only
            throw;
        }
        finally { endWork?.Invoke(result); }
    }
}

public static class Guard<T> {

    public static OperationOutcome<T> Run(
        Func<T> work,
        Action<OperationResult>? endWork = null) {

        var result = OperationResult.GeneralFailure;

        try {

            T value = work();
            result = OperationResult.Ok;
            return new(result, value);
        }
        catch (System.Exception ex) when (!ExceptionExtensions.IsAbort(ex)) {

            result = ex.GetOperationResult();
            return new(result, default);
        }
        catch (System.Exception ex) {

            result = ex.GetOperationResult(); // aborts only
            throw;
        }
        finally { endWork?.Invoke(result); }
    }

    public static async Task<OperationOutcome<T>> RunAsync(
        Func<Task<T>> work,
        Action<OperationResult>? endWork = null) {

        var result = OperationResult.GeneralFailure;

        try {

            T value = await work();
            result = OperationResult.Ok;
            return new(result, value);
        }
        catch (System.Exception ex) when (!ExceptionExtensions.IsAbort(ex)) {

            result = ex.GetOperationResult();
            return new(result, default);
        }
        catch (System.Exception ex) {

            result = ex.GetOperationResult(); // aborts only
            throw;
        }
        finally { endWork?.Invoke(result); }
    }
}
