using LocalAgent.Core;

namespace LocalAgent.App;

public partial class App : Application {

    public static Permissions Perms { get; private set; } = null!;
    private readonly string _modelPath;

    public App() {

		InitializeComponent();

        string root = Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath;
        _modelPath = Path.Combine(root, "Qwen3-4B-Instruct-2507-Q4_K_M.gguf");
        ModelLoader.ModelPath = _modelPath;

        Directory.CreateDirectory(Path.Combine(root, "Temp"));
        Perms = new(root);
    }

	protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());
}
