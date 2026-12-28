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

        foreach (var state in ModelStates.All) {

            var key = new PhaseKey(
                EnumKey.Create(state),
                EnumKey.Create(CycleEnum.AssemblingPrompt));

            string name = state.ToString().ToLowerInvariant();

            if (await ReadAssetAsync($"{name}.prompt") is { } prompt) {

                string[] parts = TextValidator.PromptSectionRegex().Split(
                    prompt.ReplaceLineEndings("\n"));

                int size = parts.Length;

                // Phase prompt is missing
                if (size < 2) {

                    status |= InitializationStatus.MissingPhasePrompt;
                    continue;
                }

                var phasePrompt = new PhasePrompt(
                    parts[2],
                    size > 3
                        ? parts[4]
                        : null);

                ModelPrompts.SetPhasePrompt(key, phasePrompt);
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
