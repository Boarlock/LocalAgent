
namespace LocalAgent.App;

public partial class App : Application {

    public ModelLoader Loader { get; }
    public ModelPrompts Prompts { get; } = new();

    public string AppRootPath { get; } = Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath;
    public string ModelPath { get; }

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
        Loader = new(ModelPath);

        Directory.CreateDirectory(Path.Combine(tempDir.FullName, "Read"));
        Directory.CreateDirectory(Path.Combine(tempDir.FullName, "Restore"));
    }

	protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());
}
