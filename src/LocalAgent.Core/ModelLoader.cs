using LLama;
using LLama.Common;

namespace LocalAgent.Core;

public sealed class ModelLoader :IDisposable {

    public static string ModelPath = null!;

    private LLamaWeights? _weights;
    private LLamaContext? _context;

    public bool IsLoaded => _weights is not null;

    public async Task LoadModel(uint contextSize = 8192) {

        if (string.IsNullOrWhiteSpace(ModelPath) || !File.Exists(ModelPath)) {

            throw new FileNotFoundException("GGUF model file was not found.", ModelPath);
        }

        // Release any previously loaded model/context before loading a new one
        Dispose();

        var parameters = new ModelParams(ModelPath) {
            ContextSize = contextSize,
            GpuLayerCount = 0 // Android CPU backend runs layers on CPU
        };

        // Step 1: Load model weights from the GGUF file
        _weights = await LLamaWeights.LoadFromFileAsync(parameters);

        // Step 2 (optional when verifying load): Create an inference context
        _context = _weights.CreateContext(parameters);
    }

    public void Dispose() {

        _context?.Dispose();
        _context = null;

        _weights?.Dispose();
        _weights = null;
    }
}
