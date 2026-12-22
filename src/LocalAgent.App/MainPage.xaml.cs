using System.Runtime.CompilerServices;

namespace LocalAgent.App;

public partial class MainPage : ContentPage {

    public App App { get; }

    public bool IsNotLoading => !IsLoading;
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

    private string ModelPath
        => App.ModelPath;
    private string _status = "Not loaded";
    private bool _isLoading;

	public MainPage() {

		InitializeComponent();

        BindingContext = this;
        App = (App)Application.Current!;
    }

    public async void OnLoadModel(object? sender, EventArgs e) {

        if (IsLoading)
            return;

        IsLoading = true;
        Status = "Loading model…";
        

        try {

            using Stream stream = await FileSystem.OpenAppPackageFileAsync("luna_system_prompt.txt");
            using StreamReader reader = new(stream);
            App.Prompts.SetSystemPrompt(await reader.ReadToEndAsync());
        }
        catch (Exception ex) {

            Status = $"System prompt load failed: {ex.GetType().Name}: {ex.Message}";
            IsLoading = false;
            return;
        }

        try {

            App.Loader.Dispose();
            await App.Loader.LoadModel();
        }
        catch (Exception ex) {

            Status = $"Model load failed: {ex.GetType().Name}: {ex.Message}\n{DiagnoseModelPath()}";
            IsLoading = false;
            return;
        }

        Status = App.Loader.IsLoaded ? "Loaded successfully" : $"Model load failed: {DiagnoseModelPath()}";
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null) {

        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private string DiagnoseModelPath() {

        var dir = Path.GetDirectoryName(ModelPath);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Path: {ModelPath}");
        sb.AppendLine($"Exists: {File.Exists(ModelPath)}");

        if (File.Exists(ModelPath))
            sb.AppendLine($"Size: {new FileInfo(ModelPath).Length:N0}");

        sb.AppendLine($"Dir exists: {Directory.Exists(dir)}");

        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir))
                sb.AppendLine($" {Path.GetFileName(f)} ({new FileInfo(f).Length:N0})");

        return sb.ToString();
    }
}
