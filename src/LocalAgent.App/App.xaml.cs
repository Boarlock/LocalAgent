using LocalAgent.Core;

namespace LocalAgent.App;

public partial class App : Application {

    public string AppRootPath { get; } = Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath;
    public string ModelPath { get; }

    public DirectoryInfo? ModelsDir { get; }
    public DirectoryInfo? TempDir { get; }

    public static Permissions Perms { get; } = new();
    public static List<TaskState> Tasks { get; } = [];

    public App() {

		InitializeComponent();

        ModelsDir = Directory.CreateDirectory(Path.Combine(AppRootPath, "Models"));
        TempDir = Directory.CreateDirectory(Path.Combine(AppRootPath, "Temp"));

        ModelPath = Path.Combine(ModelsDir.FullName, "Qwen3-4B-Instruct-2507-Q4_K_M.gguf");
        ModelLoader.ModelPath = ModelPath;
    }

    public void Begin() {

        Tasks.Add(new());
    }

	protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());
}
