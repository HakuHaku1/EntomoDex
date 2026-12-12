using GagambaDex.Views;

namespace GagambaDex
{
	public partial class AppShell : Shell
	{
		public AppShell(
			DexPage dexPage,
			ScanPage scanPage,
			CollectionPage collectionPage,
			SettingsPage settingsPage)
		{
			InitializeComponent();

			var tabBar = new TabBar();
			tabBar.Items.Add(new ShellContent
			{
				Title = "Dex",
				Route = "DexPage",
				Content = dexPage
			});
			tabBar.Items.Add(new ShellContent
			{
				Title = "Scan",
				Route = "ScanPage",
				Content = scanPage
			});
			tabBar.Items.Add(new ShellContent
			{
				Title = "Collection",
				Route = "CollectionPage",
				Content = collectionPage
			});
			tabBar.Items.Add(new ShellContent
			{
				Title = "Settings",
				Route = "SettingsPage",
				Content = settingsPage
			});
			Items.Add(tabBar);

			Routing.RegisterRoute("SpeciesDetailPage", typeof(SpeciesDetailPage));
		}
	}
}
