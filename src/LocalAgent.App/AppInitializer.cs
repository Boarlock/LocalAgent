using LocalAgent.StateMachine;
using LocalAgent.Core;
using System.Diagnostics;

namespace LocalAgent.App;

public static class AppInitializer {

    public static async Task<bool> InitializeAsync() {

        if (await ReadAssetAsync("luna_system_prompt.txt") is not { } systemPrompt)
            return false;

        ModelPrompts.SetSystemPrompt(systemPrompt);

        foreach (var (state, phaseFile, errorFile) in Phases) {

            var key = new PhaseKey(
                EnumKey.Create(state),
                EnumKey.Create(CycleEnum.AssemblingPrompt));

            if (await ReadAssetAsync(phaseFile) is not { } phasePrompt ||
                await ReadAssetAsync(errorFile) is not { } errorPrompt)
                return false;

            ModelPrompts.SetPhasePrompt(key, phasePrompt);
            ModelPrompts.SetErrorPrompt(key, errorPrompt);
        }

        return true;
    }

    private static readonly (StatesEnum State, string PhaseFile, string ErrorFile)[] Phases =
        [
        (StatesEnum.Planning, "planning_phase_prompt.txt", "planning_error_prompt.txt"),
        (StatesEnum.Executing, "executing_phase_prompt.txt", "executing_error_prompt.txt"),
        (StatesEnum.Replanning, "replanning_phase_prompt.txt", "replanning_error_prompt.txt"),
        (StatesEnum.Synthesizing, "synthesizing_phase_prompt.txt", "synthesizing_error_prompt.txt")
        
        ];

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
