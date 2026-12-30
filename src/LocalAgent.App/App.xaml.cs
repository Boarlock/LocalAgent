using System.Runtime.CompilerServices;

namespace LocalAgent.App;

public partial class App : Application {

    public AgentJob? Job { get; private set; }

    public Task<bool> LoadModelRequest(ModelEntry modelEntry)
        => StartJob(token => Link.LoadModel(modelEntry, token));

    public Task<bool> TaskStartRequest(
        string userPrompt,
        IProgress<AgentUpdate> progress) {

        if (Link.Loaded is null)
            return Task.FromResult(false);

        CurrentTask = new AgentTask(this, userPrompt, progress);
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

    public async Task<string> PromptUserRequest(CancellationToken token) {

        _userResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WaitingForUser = true;

        try {

            return await _userResponse.Task.WaitAsync(token);
        }
        finally {

            WaitingForUser = false;
            _userResponse = null;
        }
    }

    public void SubmitUserResponse(string response)
        => _userResponse?.TrySetResult(response);

    public void Cancel()
        => Job?.Cancel();

    public ModelLink Link { get; } = new();
    public ModelPrompts Prompts { get; } = new();

    private static readonly string _appRootPath = Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath;

    public readonly string ModelDir;
    public readonly string RestoreDir;

    public readonly string RestoreJson;

    public AgentTask? CurrentTask { get; private set; }

    private bool _initialized;
    private bool _notifications;
    private bool _waitingForUser;
    private TaskCompletionSource<string>? _userResponse;

    public bool Initialized {

        get => _initialized;
        private set => SetProperty(ref _initialized, value);
    }

    public bool Notifications {

        get => _notifications;
        private set => SetProperty(ref _notifications, value);
    }

    public bool WaitingForUser {

        get => _waitingForUser;
        private set => SetProperty(ref _waitingForUser, value);
    }

    public App() {

		InitializeComponent();

        var modelsDir = Directory.CreateDirectory(Path.Combine(_appRootPath, "Models"));
        var tempDir = Directory.CreateDirectory(Path.Combine(_appRootPath, "Temp"));
        var restoreDir = Directory.CreateDirectory(Path.Combine(tempDir.FullName, "Restore"));

        ModelDir = modelsDir.FullName;
        RestoreDir = restoreDir.FullName;
        RestoreJson = Path.Combine(tempDir.FullName, "restore_entries.json");
    }

    public static MainActivity Activity {

        get => Platform.CurrentActivity as MainActivity
            ?? throw new InvalidOperationException("MainActivity is unavailable");
    }

    public static Uri[] PersistedUris
        => [ .. Android.App.Application.Context
               .ContentResolver!
               .PersistedUriPermissions
               .Where(p => p?.Uri is not null)
               .Select(p => p.Uri!) ];

    protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());

    protected override async void OnStart() {

        base.OnStart();

        try {

            var result = await AppInitializer.InitializeAsync();

            // Anything other than NotificationPermissionNotGiven and Okay means Initialized is false
            Initialized = (result & ~InitializationStatus.NotificationPermissionNotGiven) == 0;

            if (!result.HasFlag(InitializationStatus.NotificationPermissionNotGiven))
                Notifications = true;
        }
        catch (Exception ex) {

            System.Diagnostics.Debug.WriteLine($"Init failed: {ex.Message}");
        }
    }

    private async Task<bool> StartJob(
        Func<CancellationToken,
        Task> work) {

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
