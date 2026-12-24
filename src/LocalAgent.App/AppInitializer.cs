using LocalAgent.StateMachine;
using LocalAgent.Core;

namespace LocalAgent.App;

public class AppInitializer {

    public static async Task<bool> InitializeAsync() {

        try {

            using Stream stream = await FileSystem.OpenAppPackageFileAsync("luna_system_prompt.txt");
            using StreamReader reader = new(stream);
            string systemPrompt = await reader.ReadToEndAsync();

            if (string.IsNullOrWhiteSpace(systemPrompt))
                return false;

            ModelPrompts.SetSystemPrompt(systemPrompt);

            using Stream stream2 = await FileSystem.OpenAppPackageFileAsync("planning_phaseprompt.txt");
            using StreamReader reader2 = new(stream);
            string planingPrompt = await reader.ReadToEndAsync();

            if (string.IsNullOrWhiteSpace(planingPrompt))
                return false;

            ModelPrompts.SetPhasePrompt(
                new(EnumKey.Create(StatesEnum.Planning), EnumKey.Create(CycleEnum.AssemblingPrompt)),
                planingPrompt);

            return true;
        }
        catch (System.Exception) {

            return false;
        }
    }
}
