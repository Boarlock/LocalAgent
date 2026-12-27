using LocalAgent.StateMachine;
using System.Diagnostics;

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

            if (await ReadAssetAsync($"{name}_phase_prompt.txt") is { } phasePrompt)
                ModelPrompts.SetPhasePrompt(key, phasePrompt);
            else
                status |= InitializationStatus.MissingPhasePrompt;

            if (await ReadAssetAsync($"{name}_error_prompt.txt") is { } errorPrompt)
                ModelPrompts.SetErrorPrompt(key, errorPrompt);
            else
                status |= InitializationStatus.MissingErrorPrompt;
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
