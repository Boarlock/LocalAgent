using LocalAgent.Core;

namespace LocalAgent.App;

public partial class App : Application {

    private readonly string _modelPath = Path.Combine(Android.App.Application.Context.GetExternalFilesDir(null)!.AbsolutePath, "Qwen3-4B-Instruct-2507-Q4_K_M.gguf");

    public App() {

		InitializeComponent();

        ModelLoader.ModelPath = _modelPath;
    }

	protected override Window CreateWindow(IActivationState? activationState)
        => new(new AppShell());
}
