using Microsoft.ML.Tokenizers;

namespace LocalAgent.App;

public static class Utilities {

    public static async Task<int> GetTokenCount(
        string modelName,
        string prompt) {

        using Stream vocabStream = await FileSystem.OpenAppPackageFileAsync($"Vocabs/{modelName}-Vocab.json");
        using Stream mergesStream = await FileSystem.OpenAppPackageFileAsync($"Merges/{modelName}-Merges.txt");

        Tokenizer tokenizer = BpeTokenizer.Create(vocabStream, mergesStream);
        return tokenizer.CountTokens(prompt);
    }
}
