using Microsoft.Extensions.DependencyInjection;
using GagambaDex.Services;
using GagambaDex.Views;

namespace GagambaDex
{
	public partial class App : Application
	{
		private readonly LoadingPage _loadingPage;

		public App(LoadingPage loadingPage, SettingsService settingsService)
		{
			InitializeComponent();
			_loadingPage = loadingPage;
			settingsService.ApplyTheme();
		}

		protected override Window CreateWindow(IActivationState? activationState)
		{
			return new Window(_loadingPage);
		}
	}
}