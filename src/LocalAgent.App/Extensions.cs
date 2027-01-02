
namespace LocalAgent.App;

public static class StringExtensions {

    public static bool IsWhiteSpace(this string value) {

        for (int i = 0; i < value.Length; i++) {

            if (!char.IsWhiteSpace(value[i]))
                return false;
        }

        return true;
    }
}

public static class ExceptionExtensions {

    public static bool IsAbort(System.Exception ex)
        => ex is System.OutOfMemoryException
            or Java.Lang.OutOfMemoryError
            or System.OperationCanceledException
            or Android.OS.OperationCanceledException
            or Java.Util.Concurrent.CancellationException;

    public static System.Exception ToException(
        this OperationResult result,
        CancellationToken token)
        => result is OperationResult.Cancelled
            ? new OperationCanceledException(token)
            : new AgentTaskException(result);

    public static OperationResult GetOperationResult(this System.Exception ex)
        => ex switch {

            // AgentTaskException
            AgentTaskException agent
                => agent.Result,

            // LLamaSharp errors
            LLama.Exceptions.LLamaDecodeError
                => OperationResult.DecodingFailed,
            LLama.Exceptions.ContextOverflowException
                => OperationResult.ContextOverflow,

            // Access & permissions
            System.Security.SecurityException or
            Java.Lang.SecurityException or
            System.UnauthorizedAccessException
                => OperationResult.PermissionDenied,

            Java.Lang.UnsupportedOperationException or
            System.NotSupportedException
                => OperationResult.NotSupportedByProvider,

            // Validation & bad arguments / URIs
            Java.Lang.IllegalArgumentException or
            System.UriFormatException or
            Android.Net.ParseException
                => OperationResult.InvalidURI,

            System.ArgumentException
                => OperationResult.InvalidArguments,

            // Target state / missing files
            Java.IO.FileNotFoundException or
            System.IO.FileNotFoundException or
            System.IO.DirectoryNotFoundException
                => OperationResult.NotFound,

            // Content & encoding
            System.Text.DecoderFallbackException or
            Java.Nio.Charset.CharacterCodingException
                => OperationResult.EncodingError,

            // User & run control
            System.OperationCanceledException or
            Android.OS.OperationCanceledException or
            Java.Util.Concurrent.CancellationException
                => OperationResult.Cancelled,

            System.TimeoutException or
            Java.Util.Concurrent.TimeoutException
                => OperationResult.TimedOut,

            // Provider / remote / IPC
            Android.OS.RemoteException or // also covers DeadObjectException / TransactionTooLargeException
            Android.Database.StaleDataException or
            Java.Lang.IllegalStateException
                => OperationResult.ProviderUnavailable,

            // Database & cache
            Android.Database.SQLException
                => OperationResult.DatabaseFailure,

            // Storage & memory
            System.OutOfMemoryException or
            Java.Lang.OutOfMemoryError
                => OperationResult.OutOfMemory,

            // Specific POSIX/errno failures (must come before general IOException)
            Android.Systems.ErrnoException errnoEx
                => errnoEx.Errno switch {

                    var e when e == Android.Systems.OsConstants.Enospc ||
                           e == Android.Systems.OsConstants.Edquot
                    => OperationResult.StorageFull,

                    var e when e == Android.Systems.OsConstants.Eacces ||
                           e == Android.Systems.OsConstants.Eperm
                    => OperationResult.PermissionDenied,

                    var e when e == Android.Systems.OsConstants.Enoent
                    => OperationResult.NotFound,

                    var e when e == Android.Systems.OsConstants.Eexist
                    => OperationResult.AlreadyExists,

                    var e when e == Android.Systems.OsConstants.Eisdir
                    => OperationResult.NotAFile,

                    var e when e == Android.Systems.OsConstants.Enotdir
                    => OperationResult.NotADirectory,

                    var e when e == Android.Systems.OsConstants.Enotempty
                    => OperationResult.DirectoryNotEmpty,

                    var e when e == Android.Systems.OsConstants.Exdev
                    => OperationResult.CrossProviderMove,

                    var e when e == Android.Systems.OsConstants.Enametoolong
                    => OperationResult.InvalidName,

                    _ => OperationResult.IoError
                },

            // General I/O (keep after specific subclasses like FileNotFoundException)
            Java.IO.IOException or System.IO.IOException
                => OperationResult.IoError,

            _ => OperationResult.GeneralFailure
        };
}
