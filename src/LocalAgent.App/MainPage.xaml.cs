using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LocalAgent.App;

public partial class MainPage : ContentPage {

    private readonly App _app;

    public bool PromptingAvailable
        => IsNotWorking && LoadedSuccessfully && _app.Initialized ||
        LoadedSuccessfully && _app.Initialized && _app.WaitingForUser;

    public bool IsNotWorking
        => !IsWorking;

    public string Status {

        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public string Output {

        get => _output;
        private set => SetProperty(ref _output, value);
    }

    public bool LoadedSuccessfully {

        get => _loadedSuccessfully;
        private set {

            if (SetProperty(ref _loadedSuccessfully, value))
                OnPropertyChanged(nameof(PromptingAvailable));
        }
    }

    public bool IsWorking {

        get => _isWorking;
        private set {

            if (SetProperty(ref _isWorking, value)) {

                OnPropertyChanged(nameof(IsNotWorking));
                OnPropertyChanged(nameof(PromptingAvailable));
            }
        }
    }

    private string _status = "Not loaded";
    private string _output = "";

    private bool _isWorking;
    private bool _loadedSuccessfully;

    public MainPage() {

        _app = (App)Application.Current!;
        _app.PropertyChanged += OnAppPropertyChanged;

        InitializeComponent();
        BindingContext = this;
    }

    public void OnCancel(object? sender, EventArgs e) => _app.Cancel();

    public async void OnLoadQwen35_4B(object? sender, EventArgs e)
        => await OnLoadModel(ModelCatalog.Qwen35_4B);

    public async void OnLoadQwen35_9B(object? sender, EventArgs e)
        => await OnLoadModel(ModelCatalog.Qwen35_9B);

    public async Task OnLoadModel(ModelEntry modelEntry) {

        if (IsWorking)
            return;

        IsWorking = true;
        LoadedSuccessfully = false;
        Status = "Loading model…";
        OperationResult result;

        try {

            result = await Guard.RunAsync(async () => {

                return await _app.LoadModelRequest(modelEntry);

            }, _ => {

                IsWorking = false;
            });

            LoadedSuccessfully = result is OperationResult.Ok;
        }
        catch (System.OperationCanceledException) { result = OperationResult.Cancelled; }

        Status = result switch {

            OperationResult.Ok => "Loaded successfully",
            OperationResult.Cancelled => "Loading cancelled",
            _ => $"Loading failed: {result}"
        };
    }

    public async void OnSubmitData(object? sender, EventArgs e) {

        if (_app.WaitingForUser) {

            if (!TextValidator.IsValidPrompt(Prompt.Text)) {

                Status = "Prompt is empty, too long, or has reserved tokens.";
                return;
            }

            _app.SubmitUserResponse(Prompt.Text);
            Prompt.Text = "";
            return;
        }

        if (IsWorking)
            return;

        if (StorageAccess.PersistedUris.Length == 0)
            if (await AndroidPlatform.Activity.RequestPermissionAsync() is false)
                return;

        if (!TextValidator.IsValidPrompt(Prompt.Text)) {

            Status = "Prompt is empty, too long, or has reserved tokens.";
            return;
        }

        IsWorking = true;
        OperationResult result;

        try {

            result = await Guard.RunAsync(async () => {

                string prompt = Prompt.Text;

                Output = "";
                Prompt.Text = "";

                var progress = new Progress<AgentUpdate>(update => {

                    if (update.Status is not null)
                        Status = update.Status;

                    if (update.Output is not null)
                        Output = update.Output;
                });

                return await _app.TaskStartRequest(prompt, progress);

            }, _ => {

                IsWorking = false;
            });

        }
        // Guard lets Cancelled and OOM fall through
        catch (System.OperationCanceledException) { result = OperationResult.Cancelled; }

        Status = result switch {

            OperationResult.Ok => "Finished task",
            OperationResult.NotStarted => Status,
            OperationResult.Cancelled => "Task cancelled",
            _ => $"Task failed: {result}"
        };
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

    private void OnAppPropertyChanged(object? sender, PropertyChangedEventArgs e) {

        if (e.PropertyName == nameof(_app.Initialized))
            OnPropertyChanged(nameof(PromptingAvailable));

        if (e.PropertyName == nameof(_app.WaitingForUser))
            OnPropertyChanged(nameof(PromptingAvailable));
    }

    private string DiagnoseModelPath(ModelEntry modelEntry) {

        string modelPath = Path.Combine(_app.ModelDir, modelEntry.FileName);

        var dir = Path.GetDirectoryName(modelPath);
        var sb = new System.Text.StringBuilder();

        sb.AppendLine($"Path: {modelPath}");
        sb.AppendLine($"Exists: {File.Exists(modelPath)}");

        if (File.Exists(modelPath))
            sb.AppendLine($"Size: {new FileInfo(modelPath).Length:N0}");

        sb.AppendLine($"Dir exists: {Directory.Exists(dir)}");

        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir))
                sb.AppendLine($" {Path.GetFileName(f)} ({new FileInfo(f).Length:N0})");

        return sb.ToString();
    }
}
