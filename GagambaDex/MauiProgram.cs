using Microsoft.Extensions.Logging;
using GagambaDex.Services;
using GagambaDex.ViewModels;
using GagambaDex.Views;

namespace GagambaDex
{
	public static class MauiProgram
	{
		public static MauiApp CreateMauiApp()
		{
			var builder = MauiApp.CreateBuilder();
			builder
				.UseMauiApp<App>()
				.ConfigureFonts(fonts =>
				{
					fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
					fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
				});

			builder.Services.AddSingleton<DatabaseService>();
			builder.Services.AddSingleton<FileService>();
			builder.Services.AddSingleton<FirstLaunchService>();
			builder.Services.AddSingleton<SettingsService>();
			builder.Services.AddSingleton<RestApiService>();
			builder.Services.AddSingleton<InsectClassifierService>();
			builder.Services.AddTransient<LoadingViewModel>();
			builder.Services.AddTransient<LoadingPage>();
			builder.Services.AddTransient<SettingsViewModel>();
			builder.Services.AddTransient<SettingsPage>();
			builder.Services.AddTransient<DexViewModel>();
			builder.Services.AddTransient<DexPage>();
			builder.Services.AddTransient<SpeciesDetailViewModel>();
			builder.Services.AddTransient<SpeciesDetailPage>();
			builder.Services.AddTransient<ScanViewModel>();
			builder.Services.AddTransient<ScanPage>();
			builder.Services.AddTransient<CollectionViewModel>();
			builder.Services.AddTransient<CollectionPage>();
			builder.Services.AddTransient<AppShell>();

#if DEBUG
			builder.Logging.AddDebug();
#endif

			return builder.Build();
		}
	}
}
