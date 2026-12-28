using LocalAgent.StateMachine;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace LocalAgent.App;

public static class AppInitializer {

    public static async Task<InitializationStatus> InitializeAsync() {

        var status = InitializationStatus.Ok;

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

        try {

            using Stream stream = await FileSystem.OpenAppPackageFileAsync(fileName);
            using StreamReader reader = new(stream);
            string text = await reader.ReadToEndAsync();

            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (System.Exception ex) {

            Debug.WriteLine($"Error reading {fileName}: {ex}");
            return null;
        }
    }
}
