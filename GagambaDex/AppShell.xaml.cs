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

			var flyout = new FlyoutItem
			{
				Title = "GagambaDex",
				Route = "menu"
			};
			flyout.Items.Add(new ShellContent
			{
				Title = "Field Guide",
				Route = "FlyoutDexPage",
				Content = dexPage
			});
			flyout.Items.Add(new ShellContent
			{
				Title = "Insect Scanner",
				Route = "FlyoutScanPage",
				Content = scanPage
			});
			flyout.Items.Add(new ShellContent
			{
				Title = "Field Collection",
				Route = "FlyoutCollectionPage",
				Content = collectionPage
			});
			flyout.Items.Add(new ShellContent
			{
				Title = "Settings",
				Route = "FlyoutSettingsPage",
				Content = settingsPage
			});
			Items.Add(flyout);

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
