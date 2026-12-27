using LLama;
using LLama.Common;
using LLama.Native;
using LLama.Sampling;
using System.Text;
using System.Runtime.InteropServices;

namespace LocalAgent.App;

public sealed class ModelLink(string modelDir) : IDisposable {

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] // Matches C calling convention
    [return: MarshalAs(UnmanagedType.I1)] // Return bool as a single byte
    private delegate bool AbortCallback(IntPtr data);

    public ModelEntry? Loaded
        => _loaded;
    public LLamaWeights? Weights
        => _weights;
    public StatelessExecutor? Executor
        => _executor;

    private readonly SemaphoreSlim _gate = new(1, 1);

    private ModelEntry? _loaded;
    private LLamaWeights? _weights;
    private StatelessExecutor? _executor;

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
                GpuLayerCount = 0, // Android CPU backend runs layers on CPU
                Threads = 4,       // Might be modified later
                BatchThreads = 4   // Used for reading the prompt
            };

            LLamaWeights? weights = null;

            try {

                weights = await LLamaWeights.LoadFromFileAsync(parameters, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                var executor = new StatelessExecutor(weights, parameters);
                cancellationToken.ThrowIfCancellationRequested();

                _executor = executor;
                _weights = weights;
                _loaded = modelEntry;
            }
            catch {

                weights?.Dispose();
                throw;
            }
        }
        finally {

            _gate.Release();
        }
    }

    public int CountTokens(
        string text,
        bool special = true) {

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

    public async Task<OperationResult> GenerateAsync(
        string prompt,
        float temperature,
        int maxTokens,
        CancellationToken token,
        IProgress<AgentUpdate> progress) {

        await _gate.WaitAsync(token);

        // Abort callback condition
        AbortCallback abort = _
            => token.IsCancellationRequested;

        try {

            var executor = _executor
                ?? throw new InvalidOperationException("Model is not loaded");

            var options = new InferenceParams {

                MaxTokens = maxTokens,
                SamplingPipeline = new DefaultSamplingPipeline {

                    Temperature = temperature
                }
            };

            var output = new StringBuilder();
            await using var pieces = executor.InferAsync(prompt, options, token).GetAsyncEnumerator(token);
            var next = pieces.MoveNextAsync();

            NativeApi.llama_set_abort_callback(
                executor.Context.NativeHandle,
                Marshal.GetFunctionPointerForDelegate(abort), // Memory address of delegate
                IntPtr.Zero); // Optional data

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            double firstToken = 0;
            int count = 0;

            while (await next) {

                if (count++ == 0)
                    firstToken = stopwatch.Elapsed.TotalSeconds;

                output.Append(pieces.Current);
                progress.Report(new AgentUpdate(Output: output.ToString()));
                next = pieces.MoveNextAsync();
            }

            token.ThrowIfCancellationRequested();

            progress.Report(new AgentUpdate(Output:
                $"{output}\n\nprompt={CountTokens(prompt)} first={firstToken:F1}s " +
                $"reply={count} total={stopwatch.Elapsed.TotalSeconds:F1}s\n" +
                Marshal.PtrToStringAnsi(NativeApi.llama_print_system_info())));

            return OperationResult.Ok;
        }
        catch (System.Exception ex) {

            token.ThrowIfCancellationRequested();   // throws back to MainPage
            return ex.GetOperationResult();
        }
        finally {

            GC.KeepAlive(abort);
            _gate.Release();
        }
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

        _weights?.Dispose();

        _weights = null;
        _executor = null;
        _loaded = null;
    }
}
