using LocalAgent.Core;
using System.Runtime.CompilerServices;

namespace LocalAgent.App;

public partial class MainPage : ContentPage {

    private string _status = "Not loaded";
    private bool _isLoading;
    private ModelLoader? _loader;

    public string Status {

        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public bool IsLoading {

        get => _isLoading;
        private set {

            if (SetProperty(ref _isLoading, value))
                OnPropertyChanged(nameof(IsNotLoading));
        }
    }

    public bool IsNotLoading => !IsLoading;

	public MainPage() {

		InitializeComponent();

        BindingContext = this;
	}

    public async void OnLoadModel(object? sender, EventArgs e) {

        if (IsLoading)
            return;

        IsLoading = true;
        Status = "Loading model…";

        try {

            _loader?.Dispose();
            _loader = new ModelLoader();
            await _loader.LoadModel();
            Status = _loader.IsLoaded ? "Loaded successfully" : "Model load failed.";

            // Load system prompt
            using Stream stream = await FileSystem.OpenAppPackageFileAsync("luna_system_prompt.txt");
            using StreamReader reader = new(stream);
            App app = (App)Application.Current!;
            app.Prompts.InitSystemPrompt(await reader.ReadToEndAsync());
        }
        catch (Exception ex) {

            Status = $"Load failed: {ex.GetType().Name}: {ex.Message}\n{DiagnoseModelPath()}";
        }
        finally {

            IsLoading = false;
        }
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null) {

        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private string DiagnoseModelPath() {

        var app = (App)Microsoft.Maui.Controls.Application.Current!;
        var path = app.ModelPath;
        var dir = Path.GetDirectoryName(path);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Path: {path}");
        sb.AppendLine($"Exists: {File.Exists(path)}");

        if (File.Exists(path))
            sb.AppendLine($"Size: {new FileInfo(path).Length:N0}");

        sb.AppendLine($"Dir exists: {Directory.Exists(dir)}");

        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir))
                sb.AppendLine($" {Path.GetFileName(f)} ({new FileInfo(f).Length:N0})");

        return sb.ToString();
    }
}
