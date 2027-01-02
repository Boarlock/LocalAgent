using System.Runtime.CompilerServices;

namespace LocalAgent.App;

public partial class App : Application {

    public static readonly Guid AppId = new(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    public Task<OperationResult> LoadModelRequest(
        ModelEntry modelEntry,
        IProgress<AgentUpdate> progress)
        => StartJob(token => _link.LoadModel(modelEntry, progress, token));

    public Task<OperationResult> TaskStartRequest(
        string userPrompt,
        IProgress<AgentUpdate> progress) {

        if (_link.Loaded is null)
            return Task.FromResult(OperationResult.InProgress);

        _currentTask = new AgentTask(this, userPrompt, progress);
        return StartJob(token => _currentTask.StartTask(token));
    }

    public async Task<string?> PromptModelRequest(
        string modelPrompt,
        float temperature,
        int maxTokens,
        string? grammar,
        CancellationToken token,
        IProgress<AgentUpdate> progress)
        => await _link.GenerateAsync(modelPrompt, temperature, maxTokens, grammar, token, progress);

    // No need to wrap in Guard, can't really throw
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

    private readonly ModelLink _link;

    private AgentTask? _currentTask;
    private AgentJob? _job;

    private TaskCompletionSource<string>? _userResponse;

    private readonly string _appRootPath = AndroidApp.Context.GetExternalFilesDir(null)!.AbsolutePath;

    public readonly string ModelDir;
    public readonly string RestoreDir;
    public readonly string RestoreJson;

    private bool _initialized;
    private bool _notifications;
    private bool _waitingForUser;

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

    public AgentJob? Job {

        get => _job;
        private set => SetProperty(ref _job, value);
    }

    public App() {

		InitializeComponent();

        _link = new(this);

        var modelsDir = Directory.CreateDirectory(Path.Combine(_appRootPath, "Models"));
        var tempDir = Directory.CreateDirectory(Path.Combine(_appRootPath, "Temp"));
        var restoreDir = Directory.CreateDirectory(Path.Combine(tempDir.FullName, "Restore"));

        ModelDir = modelsDir.FullName;
        RestoreDir = restoreDir.FullName;
        RestoreJson = Path.Combine(tempDir.FullName, "restore_entries.json");
    }

    protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());

    protected override async void OnStart() {

        base.OnStart();

        InitializationStatus status = InitializationStatus.Ok;

        var result = await Guard.RunAsync(async () => {

            status = await AppInitializer.InitializeAsync();

            return OperationResult.Ok;
        });

        if (result is OperationResult.Ok) {

            // Anything other than NotificationPermissionNotGiven and Okay means Initialized is false
            Initialized = (status & ~InitializationStatus.NotificationPermissionNotGiven) == 0;

            if (!status.HasFlag(InitializationStatus.NotificationPermissionNotGiven))
                Notifications = true;

            DebugLog.Transcript(AppId, "APP", "INITIALIZATION", $"Initialized: {Initialized}|Notifications: {Notifications}");
            return;
        }

        DebugLog.Transcript(AppId, "APP", "INITIALIZATION FAIL", result.ToString());
    }

    private async Task<OperationResult> StartJob(
        Func<CancellationToken,
        Task> work) {

        // Busy / Ignored
        if (Job is not null)
            return OperationResult.NotStarted;

        var job = Job = new AgentJob(work);

        return await Guard.RunAsync(async () => {

            var context = AndroidApp.Context;
            context.StartForegroundService(new Android.Content.Intent(context, typeof(AgentService)));

            await job.Completion;
            return OperationResult.Ok;
        }, _ => {

            Job = null;
        });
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
