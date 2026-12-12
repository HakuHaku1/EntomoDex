using GagambaDex.ViewModels;

namespace GagambaDex.Views;

public partial class SettingsPage : ContentPage
{
	private readonly SettingsViewModel _viewModel;

	public SettingsPage(SettingsViewModel viewModel)
	{
		InitializeComponent();
		_viewModel = viewModel;
		BindingContext = viewModel;
	}

	// Clicked event wired from XAML to code-behind, which then runs the view-model command.
	private void OnSaveSettingsClicked(object? sender, EventArgs e)
	{
		if (_viewModel.SaveCommand.CanExecute(null))
		{
			_viewModel.SaveCommand.Execute(null);
		}
	}

	// Toggled event wired from XAML to code-behind; the binding still updates the view model,
	// while this handler gives immediate accessibility feedback.
	private void OnDarkModeToggled(object? sender, ToggledEventArgs e)
	{
		SemanticScreenReader.Announce(e.Value ? "Dark mode on" : "Dark mode off");
	}
}
