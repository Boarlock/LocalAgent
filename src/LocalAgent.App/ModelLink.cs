using LLama;
using LLama.Common;
using LLama.Native;
using LLama.Sampling;
using System.Text;
using System.Runtime.InteropServices;

namespace LocalAgent.App;

public sealed class ModelLink(App app) {

    private readonly App _app = app;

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

    public async Task LoadModel(
        ModelEntry modelEntry,
        IProgress<AgentUpdate> progress,
        CancellationToken token) {

        string modelPath = Path.Combine(_app.ModelDir, modelEntry.FileName);

        if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
            throw OperationResult.NotFound.ToException(token);

        if (new FileInfo(modelPath).Length != modelEntry.SizeBytes)
            throw OperationResult.InvalidData.ToException(token);

        await _gate.WaitAsync(token);

        try {

            Deload();

            var parameters = new ModelParams(modelPath) {

                ContextSize = 4096, // Temporary for testing
                GpuLayerCount = 0, // Android CPU backend runs layers on CPU
                Threads = 4,       // Might be modified later
                BatchThreads = 4,   // Used for reading the prompt
                TypeK = GGMLType.GGML_TYPE_Q5_1, // For Q4KM Nanbeige, Q5_1 is used for the KV cache
                TypeV = GGMLType.GGML_TYPE_Q5_1
            };

            LLamaWeights? weights = null;

            try {

                weights = await LLamaWeights.LoadFromFileAsync(parameters, token);
                token.ThrowIfCancellationRequested();

                var executor = new StatelessExecutor(weights, parameters);
                token.ThrowIfCancellationRequested();

                _executor = executor;
                _weights = weights;
                _loaded = modelEntry;

                string report = $"""
                    Model: {modelEntry.FileName}
                    Device Memory: {DeviceInfo.TotalMemory} GB
                    Context Size: {parameters.ContextSize} tokens
                    Threads: {parameters.Threads}
                    Batch Threads: {parameters.BatchThreads}
                    Batch / ubatch: {parameters.BatchSize} / {parameters.UBatchSize}
                    GPU Layers: {parameters.GpuLayerCount}
                    KV typex: {parameters.TypeK?.ToString() ?? "default"} / {parameters.TypeV?.ToString() ?? "default"}
                    Template: {weights.Metadata.GetValueOrDefault("tokenizer.chat_template", "unknown")}
                    """;

                progress.Report(new AgentUpdate(Output: report));
                DebugLog.Transcript(App.AppId, "MODELLINK", "LOAD", report);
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

    public async Task<string?> GenerateAsync(
        string prompt,
        float temperature,
        int maxTokens,
        string? grammar,
        CancellationToken token,
        IProgress<AgentUpdate> progress) {

        await _gate.WaitAsync(token);

        // Abort callback condition
        AbortCallback abort = _
            => token.IsCancellationRequested;

        var result = await Guard<string>.RunAsync(async () => {

            var executor = _executor
                ?? throw OperationResult.NotLoaded.ToException(token);

            using var sampler = new DefaultSamplingPipeline {

                Temperature = 1.0f,
                TopP = 0.95f,
                TopK = 20,

                Grammar = grammar is null
                    ? null
                    : new Grammar(grammar, "root")
            };

            var options = new InferenceParams {

                MaxTokens = maxTokens,
                SamplingPipeline = sampler
            };

            var output = new StringBuilder();
            await using var pieces = executor.InferAsync(prompt, options, token).GetAsyncEnumerator(token);
            var next = pieces.MoveNextAsync();

            NativeApi.llama_set_abort_callback(
                executor.Context.NativeHandle,
                Marshal.GetFunctionPointerForDelegate(abort), // Memory address of delegate
                IntPtr.Zero); // Optional data

            while (await next) {

                output.Append(pieces.Current);
                progress.Report(new AgentUpdate(Output: output.ToString()));
                next = pieces.MoveNextAsync();
            }

            token.ThrowIfCancellationRequested();

            return output.ToString();
        }, _ => {

            GC.KeepAlive(abort);
            _gate.Release();
        });

        // LLamaSharp throws a decode error for cancels
        token.ThrowIfCancellationRequested();

        if (result.Result is not OperationResult.Ok)
            throw result.Result.ToException(token);

        return result.Value;
    }

    public int CountTokens(
        string text,
        bool special = true) {

        LLamaWeights? weights = Volatile.Read(ref _weights)
            ?? throw new AgentTaskException(OperationResult.NotLoaded);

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

        ArgumentOutOfRangeException.ThrowIfNegative(tokenLimit);

        LLamaWeights weights = Volatile.Read(ref _weights)
            ?? throw new AgentTaskException(OperationResult.NotLoaded);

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

    private void Deload() {

        _weights?.Dispose();

        _weights = null;
        _executor = null;
        _loaded = null;
    }
}
