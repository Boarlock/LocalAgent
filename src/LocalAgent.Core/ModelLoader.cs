using LLama;
using LLama.Common;
using System.Text;

namespace LocalAgent.Core;

public sealed class ModelLoader : IDisposable {

    private readonly SemaphoreSlim _gate = new(1, 1);
    private LLamaWeights? _weights;
    private LLamaContext? _context;
    private bool _disposed;

    public string ModelPath = string.Empty;

    public bool IsLoaded
        => !_disposed &&
        _weights is not null &&
        _context is not null;

    public LLamaWeights Weights
        => _weights ?? throw new InvalidOperationException("Model is not loaded.");
    public LLamaContext Context
        => _context ?? throw new InvalidOperationException("Context is not created.");

    public async Task LoadModel(
        uint contextSize = 4096,
        CancellationToken cancellationToken = default) {

        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(ModelPath) ||
            !File.Exists(ModelPath))
            throw new FileNotFoundException("GGUF model file was not found.", ModelPath);

        await _gate.WaitAsync(cancellationToken);

        try {

            ObjectDisposedException.ThrowIf(_disposed, this);
            DisposeCore();

            var parameters = new ModelParams(ModelPath) {

                ContextSize = contextSize,
                GpuLayerCount = 0 // Android CPU backend runs layers on CPU
            };

            LLamaWeights? weights = null;
            LLamaContext? context = null;

            try {

                weights = await LLamaWeights.LoadFromFileAsync(parameters);
                context = weights.CreateContext(parameters);

                _weights = weights;
                _context = context;
            }
            catch {

                context?.Dispose();
                weights?.Dispose();
                throw;
            }
        }
        finally {

            _gate.Release();
        }
    }

    // special defaults to true, control tokens are counted as
    // controls and not data i.e <|im_start|>system is not text
    public int CountTokens(string text, bool special = true) {

        ObjectDisposedException.ThrowIf(_disposed, this);

        LLamaWeights? weights = Volatile.Read(ref _weights)
            ?? throw new InvalidOperationException("Model is not loaded.");

        return weights.Tokenize(text, add_bos: false, special: special, Encoding.UTF8).Length;
    }

    public void Dispose() {

        if (_disposed)
            return;

        _gate.Wait();

        try {

            if (_disposed)
                return;

            _disposed = true;
            DisposeCore();
        }
        finally {

            _gate.Release();
            _gate.Dispose();
        }
    }

    private void DisposeCore() {

        _context?.Dispose();
        _context = null;

        _weights?.Dispose();
        _weights = null;
    }
}
