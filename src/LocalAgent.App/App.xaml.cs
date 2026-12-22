
namespace LocalAgent.App;

public partial class App : Application {

    public ModelLoader Loader = new();
    public ModelPrompts Prompts = new();

    public string AppRootPath { get; } = Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath;
    public string ModelPath { get; }
    public string ReadFilesPath { get; }

    public List<AgentTask> Tasks { get; } = [];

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

        ModelPath = Path.Combine(modelsDir.FullName, "Qwen3-4B-Instruct-2507-Q4_K_M.gguf");
        ReadFilesPath = Path.Combine(tempDir.FullName, "Read");

        Directory.CreateDirectory(ReadFilesPath);
    }

	protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());
}
