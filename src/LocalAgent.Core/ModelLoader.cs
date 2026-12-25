using LLama;
using LLama.Common;
using System.Text;

namespace LocalAgent.Core;

public sealed class ModelLoader(string modelDir) : IDisposable {

    public ModelEntry? Loaded
        => _loaded;
    public LLamaWeights? Weights
        => _weights;
    public LLamaContext? Context
        => _context;

    private readonly SemaphoreSlim _gate = new(1, 1);

    private ModelEntry? _loaded;
    private LLamaWeights? _weights;
    private LLamaContext? _context;

    private bool _disposed;
    private readonly string _modelDir = modelDir;

    public async Task LoadModel(
        ModelEntry modelEntry,
        CancellationToken cancellationToken) {

        ObjectDisposedException.ThrowIf(_disposed, this);
        string modelPath = Path.Combine(_modelDir, modelEntry.FileName);

        if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
            throw new FileNotFoundException("GGUF model file was not found.", modelPath);

        if (new FileInfo(modelPath).Length != modelEntry.SizeBytes)
            throw new InvalidDataException("Model file size doesn't match the catalog. Download it again.");

        await _gate.WaitAsync(cancellationToken);

        try {

            ObjectDisposedException.ThrowIf(_disposed, this);
            DisposeCore();

            var parameters = new ModelParams(modelPath) {

                ContextSize = modelEntry.Profile.ContextSize,
                GpuLayerCount = 0 // Android CPU backend runs layers on CPU
            };

            LLamaWeights? weights = null;
            LLamaContext? context = null;

            try {

                weights = await LLamaWeights.LoadFromFileAsync(parameters, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                context = weights.CreateContext(parameters);
                cancellationToken.ThrowIfCancellationRequested();

                _loaded = modelEntry;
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

        return weights.Tokenize(
            text,
            add_bos: false,
            special: special,
            Encoding.UTF8).Length;
    }

    public ReadOnlySpan<char> SpanTokens(
        string text,
        int tokenLimit,
        bool special = true) {

        ObjectDisposedException.ThrowIf(_disposed, this);

        ArgumentOutOfRangeException.ThrowIfNegative(tokenLimit);

        LLamaWeights weights = Volatile.Read(ref _weights)
            ?? throw new InvalidOperationException("Model is not loaded.");

        ReadOnlySpan<char> span = text.AsSpan();

        if (span.IsEmpty || tokenLimit == 0)
            return span[..0];

        int low = 0;
        int high = span.Length;

        while (low < high) {

            int mid = low + (high - low + 1) / 2;

            // Avoid splitting UTF-16 surrogate pairs.
            if (mid < span.Length &&
                char.IsHighSurrogate(span[mid - 1]) &&
                char.IsLowSurrogate(span[mid])) {

                mid--;
            }

            if (mid <= low) {
                mid = low + 1;

                if (mid < span.Length &&
                    char.IsHighSurrogate(span[mid - 1]) &&
                    char.IsLowSurrogate(span[mid])) {

                    mid++;
                }
            }

            int count = weights.Tokenize(
                span[..mid].ToString(),
                add_bos: false,
                special: special,
                Encoding.UTF8).Length;

            if (count <= tokenLimit)
                low = mid;
            else
                high = mid - 1;
        }

        // Verify the actual result before returning it.
        while (low > 0) {

            if (weights.Tokenize(
                span[..low].ToString(),
                add_bos: false,
                special: special,
                Encoding.UTF8).Length <= tokenLimit)
                break;

            low--;

            if (low > 0 &&
                char.IsLowSurrogate(span[low]) &&
                char.IsHighSurrogate(span[low - 1])) {

                low--;
            }
        }

        return span[..low];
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

        _loaded = null;
    }
}
