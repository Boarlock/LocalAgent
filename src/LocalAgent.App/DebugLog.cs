using System.Diagnostics;

namespace LocalAgent.App;

public static class DebugLog {

    private const int MaxChunkLength = 2500;

    [Conditional("DEBUG")]
    public static void Info(string message)
        => Android.Util.Log.Info("luna", message);

    [Conditional("DEBUG")]
    public static void Transcript(Guid taskId, string phase, string kind, string text) {

        if (text.Length == 0) {

            Android.Util.Log.Info("luna", $"TASK={taskId:N} {phase} {kind} [empty]");
            return;
        }

        int start = 0;

        while (start < text.Length) {

            int length = Math.Min(MaxChunkLength, text.Length - start);

            // Keep a surrogate pair together when splitting long prompts.
            if (length > 0 && start + length < text.Length && char.IsHighSurrogate(text[start + length - 1]) && char.IsLowSurrogate(text[start + length]))
                length--;

            Android.Util.Log.Info("luna", $"TASK={taskId:N} {phase} {kind} [offset={start}]\n{text.Substring(start, length)}");
            start += length;
        }
    }
}
