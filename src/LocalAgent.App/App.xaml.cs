
using AndroidX.Startup;
using System.Runtime.CompilerServices;

namespace LocalAgent.App;

public partial class App : Application {

    public AgentJob? Job { get; private set; }

    public Task<bool> LoadModelRequest(ModelEntry modelEntry)
        => StartJob(token => Loader.LoadModel(modelEntry, token));

    public Task<bool> TaskStartRequest(string userPrompt) {

        if (Loader.Loaded is not { } modelInfo)
            return Task.FromResult(false);

        var task = new AgentTask(this, modelInfo, userPrompt);
        Tasks.Add(task);
        return StartJob(token => task.StartTask(token));
    }

    public async Task<string> PromptModelRequest(
        string modelPrompt,
        float temperature,
        int maxTokens,
        CancellationToken token)
        => await Loader.GenerateAsync(modelPrompt, temperature, maxTokens, token);

    public void Cancel()
        => Job?.Cancel();

    public ModelLoader Loader { get; }
    public ModelPrompts Prompts { get; } = new();

    public string AppRootPath { get; } = Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath;
    public string ModelDir { get; }
    public string TempDir { get; }

    public List<AgentTask> Tasks { get; } = [];

    private bool _initialized;
    public bool Initialized {

        get => _initialized;
        private set => SetProperty(ref _initialized, value);
    }

    public static Uri[] PersistedUris
        => [ .. Android.App.Application.Context
               .ContentResolver!
               .PersistedUriPermissions
               .Where(p => p?.Uri is not null)
               .Select(p => p.Uri!) ];

    public App() {

		InitializeComponent();

        var modelsDir = Directory.CreateDirectory(Path.Combine(AppRootPath, "Models"));
        var tempDir = Directory.CreateDirectory(Path.Combine(AppRootPath, "Temp"));

        ModelDir = modelsDir.FullName;
        TempDir = tempDir.FullName;

        Loader = new(ModelDir);

        Directory.CreateDirectory(Path.Combine(tempDir.FullName, "Read"));
        Directory.CreateDirectory(Path.Combine(tempDir.FullName, "Restore"));
    }

    protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());

    protected override async void OnStart() {

        base.OnStart();

        try {

            var result = await AppInitializer.InitializeAsync();
            Initialized = result;
        }
        catch (Exception ex) {

            System.Diagnostics.Debug.WriteLine($"Init failed: {ex.Message}");
        }
    }

    private async Task<bool> StartJob(Func<CancellationToken, Task> work) {

        // Busy / Ignored
        if (Job is not null)
            return false;

        var job = Job = new AgentJob(work);

        try {

            var context = Android.App.Application.Context;
            context.StartForegroundService(new Android.Content.Intent(context, typeof(AgentService)));

            await job.Completion;
            return true;
        }
        finally { Job = null; }
    }

    private bool SetProperty<T>(
        ref T field,
        T value,
        [CallerMemberName] string? propertyName = null) {

        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
