using LocalAgent.Core;

namespace LocalAgent.App;

public partial class App : Application {

    public ModelLoader Loader = new();
    public ModelPrompts Prompts = new();

    public string AppRootPath { get; } = Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath;
    public string ModelPath { get; }

    public DirectoryInfo? ModelsDir { get; }
    public DirectoryInfo? TempDir { get; }

    public List<AgentTask> Tasks { get; } = [];

    public static Uri[] PersistedUris
        => [ .. Android.App.Application.Context
               .ContentResolver!
               .PersistedUriPermissions
               .Where(p => p?.Uri is not null)
               .Select(p => p.Uri!) ];

    public App() {

		InitializeComponent();

        ModelsDir = Directory.CreateDirectory(Path.Combine(AppRootPath, "Models"));
        TempDir = Directory.CreateDirectory(Path.Combine(AppRootPath, "Temp"));

        ModelPath = Path.Combine(ModelsDir.FullName, "Qwen3-4B-Instruct-2507-Q4_K_M.gguf");
        Loader.ModelPath = ModelPath;
    }

    public void BeginNewTask() {

        // Get user prompt before this
        Tasks.Add(new(this));

        // Do other stuff here, get user prompt
    }

	protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());
}
