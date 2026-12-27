using System.Runtime.CompilerServices;

namespace LocalAgent.App;

public partial class App : Application {

    public static MainActivity Activity {

        get => Platform.CurrentActivity as MainActivity
            ?? throw new InvalidOperationException("MainActivity is unavailable");
    }

    public AgentJob? Job { get; private set; }

    public Task<bool> LoadModelRequest(ModelEntry modelEntry)
        => StartJob(token => Link.LoadModel(modelEntry, token));

    public Task<bool> TaskStartRequest(
        string userPrompt,
        IProgress<AgentUpdate> progress) {

        if (Link.Loaded is not { } modelInfo)
            return Task.FromResult(false);

        CurrentTask = new AgentTask(this, modelInfo, userPrompt, progress);
        return StartJob(token => CurrentTask.StartTask(token));
    }

    public async Task<string?> PromptModelRequest(
        string modelPrompt,
        float temperature,
        int maxTokens,
        string? grammar,
        CancellationToken token,
        IProgress<AgentUpdate> progress)
        => await Link.GenerateAsync(modelPrompt, temperature, maxTokens, grammar, token, progress);

    public void Cancel()
        => Job?.Cancel();

    public ModelLink Link { get; }
    public ModelPrompts Prompts { get; } = new();

    public string AppRootPath { get; } = Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath;
    public string ModelDir { get; }
    public string TempDir { get; }

    public AgentTask? CurrentTask { get; private set; }

    private bool _initialized;
    private bool _notifications;

    public bool Initialized {

        get => _initialized;
        private set => SetProperty(ref _initialized, value);
    }

    public bool Notifications {

        get => _notifications;
        private set => SetProperty(ref _notifications, value);
    }

    public static Uri[] PersistedUris
        => [ .. Android.App.Application.Context
               .ContentResolver!
               .PersistedUriPermissions
               .Where(p => p?.Uri is not null)
               .Select(p => p.Uri!) ];

    public static bool IsAbort(System.Exception ex)
        => ex is System.OutOfMemoryException
            or Java.Lang.OutOfMemoryError
            or System.OperationCanceledException
            or Android.OS.OperationCanceledException
            or Java.Util.Concurrent.CancellationException;

    public App() {

		InitializeComponent();

        var modelsDir = Directory.CreateDirectory(Path.Combine(AppRootPath, "Models"));
        var tempDir = Directory.CreateDirectory(Path.Combine(AppRootPath, "Temp"));

        ModelDir = modelsDir.FullName;
        TempDir = tempDir.FullName;

        Link = new(ModelDir);

        Directory.CreateDirectory(Path.Combine(tempDir.FullName, "Read"));
        Directory.CreateDirectory(Path.Combine(tempDir.FullName, "Restore"));
    }

    protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());

    protected override async void OnStart() {

        base.OnStart();

        try {

            var result = await AppInitializer.InitializeAsync();

            // Anything other than NotificationPermissionNotGiven and Okay means Initialized is false
            Initialized = (result & ~InitializationStatus.NotificationPermissionNotGiven) == 0;

            if (result.HasFlag(InitializationStatus.NotificationPermissionNotGiven))
                Notifications = false;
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
