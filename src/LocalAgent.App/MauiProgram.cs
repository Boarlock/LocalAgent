using Microsoft.Extensions.Logging;

namespace LocalAgent.App;

public static class MauiProgram {

	public static MauiApp CreateMauiApp() {

		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts => {

                fonts.AddFont("Roboto-Regular.ttf", "RobotoRegular");
                fonts.AddFont("Roboto-Bold.ttf", "RobotoBold");
                fonts.AddFont("Roboto-Italic.ttf", "RobotoItalic");
            });

        #if DEBUG
		builder.Logging.AddDebug();
#endif

        builder.Services.AddSingleton<AppInitializer>();

		return builder.Build();
	}
}
