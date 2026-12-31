using Android.App;
using Android.Content;
using System.Diagnostics;

namespace LocalAgent.App;

public static class AppInitializer {

    public static async Task<InitializationStatus> InitializeAsync() {

        var status = InitializationStatus.Ok;
        int memory = GetTotalMemoryInGigabytes();

        if (memory is not 0)
            DeviceInfo.SetTotalMemory(memory);
        else
            status |= InitializationStatus.MemoryNotSet;

        if (await ReadAssetAsync("luna_system_prompt.txt") is { } systemPrompt)
            ModelPrompts.SetSystemPrompt(systemPrompt);
        else
            status |= InitializationStatus.MissingSystemPrompt;

        foreach (var state in ModelInferenceStates.All) {

            string name = state.ToString().ToLowerInvariant();

            if (await ReadAssetAsync($"{name}.prompt") is { } prompt) {

                string[] sections = TextValidator.SeperatedPrompts(prompt);

                // Phase prompt is missing
                if (sections.Length == 0) {

                    status |= InitializationStatus.MissingPhasePrompt;
                    continue;
                }

                var phasePrompt = new PhasePrompt(
                    sections[0],
                    sections.Length > 1
                        ? sections[1]
                        : null);

                ModelPrompts.SetPhasePrompt(state, phasePrompt);
            }
            else
                status |= InitializationStatus.MissingPhasePrompt;
        }

        if (await Permissions.RequestAsync<Permissions.PostNotifications>() != PermissionStatus.Granted)
            status |= InitializationStatus.NotificationPermissionNotGiven;

        return status;
    }

    private static async Task<string?> ReadAssetAsync(string fileName) {

        var result = await Guard<string?>.RunAsync(async () => {

            using Stream stream = await FileSystem.OpenAppPackageFileAsync(fileName);
            using StreamReader reader = new(stream);
            string text = await reader.ReadToEndAsync();

            if (string.IsNullOrWhiteSpace(text))
                throw new AgentTaskException(OperationResult.DecodingFailed);

            return text;
        });

        if (result.Result is OperationResult.Ok)
            return result.Value;

        DebugLog.Transcript(App.AppId, "INITIALIZER", "READ FAIL", $"File Name: {fileName}|{result}");
        return null;
    }

    // Rounding is deliberate, this follows AOSP memory-limiter configuration
    private static int GetTotalMemoryInGigabytes() {

        var context = AndroidApp.Context;
        using var activityManager = (ActivityManager?)context.GetSystemService(Context.ActivityService);
        using var memInfo = new ActivityManager.MemoryInfo();

        activityManager?.GetMemoryInfo(memInfo);

        if (memInfo.TotalMem <= 0) {

            return 0;
        }

        const double gibibyte = 1024d * 1024d * 1024d;
        return (int)Math.Round(memInfo.TotalMem / gibibyte, MidpointRounding.AwayFromZero);
    }
}
