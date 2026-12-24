using LocalAgent.StateMachine;
using System.Diagnostics;

namespace LocalAgent.App;

public static class AppInitializer {

    public static async Task<bool> InitializeAsync() {

        if (await ReadAssetAsync("luna_system_prompt.txt") is not { } systemPrompt)
            return false;

        ModelPrompts.SetSystemPrompt(systemPrompt);

        foreach (var state in ModelStates.All) {

            var key = new PhaseKey(
                EnumKey.Create(state),
                EnumKey.Create(CycleEnum.AssemblingPrompt));

            string name = state.ToString().ToLowerInvariant();

            if (await ReadAssetAsync($"{name}_phase_prompt.txt") is not { } phasePrompt ||
                await ReadAssetAsync($"{name}_error_prompt.txt") is not { } errorPrompt)
                return false;

            ModelPrompts.SetPhasePrompt(key, phasePrompt);
            ModelPrompts.SetErrorPrompt(key, errorPrompt);
        }

        return true;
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
