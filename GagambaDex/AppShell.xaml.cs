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

			// A single FlyoutItem that holds several Tabs gives the Shell both a
			// flyout menu (hamburger) and a bottom tab bar at the same time.
			// AsMultipleItems lists each tab as its own entry in the flyout, while
			// the tabs render as the bottom tab bar. Each page instance is used once.
			var flyout = new FlyoutItem
			{
				Title = "EntomoDex",
				Route = "main",
				FlyoutDisplayOptions = FlyoutDisplayOptions.AsMultipleItems
			};

			flyout.Items.Add(new Tab
			{
				Title = "Dex",
				Route = "DexPage",
				Items = { new ShellContent { Content = dexPage } }
			});
			flyout.Items.Add(new Tab
			{
				Title = "Scan",
				Route = "ScanPage",
				Items = { new ShellContent { Content = scanPage } }
			});
			flyout.Items.Add(new Tab
			{
				Title = "Collection",
				Route = "CollectionPage",
				Items = { new ShellContent { Content = collectionPage } }
			});
			flyout.Items.Add(new Tab
			{
				Title = "Settings",
				Route = "SettingsPage",
				Items = { new ShellContent { Content = settingsPage } }
			});

			Items.Add(flyout);

			Routing.RegisterRoute("SpeciesDetailPage", typeof(SpeciesDetailPage));
		}
	}
}
