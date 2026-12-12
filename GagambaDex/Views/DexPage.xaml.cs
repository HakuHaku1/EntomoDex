using GagambaDex.ViewModels;

namespace GagambaDex.Views;

public partial class DexPage : ContentPage
{
	private readonly DexViewModel _viewModel;

	public DexPage(DexViewModel viewModel)
	{
		InitializeComponent();
		_viewModel = viewModel;
		BindingContext = viewModel;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		await _viewModel.InitializeAsync();
	}

	private async void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
	{
		await _viewModel.RefreshAsync();
	}

	private async void OnOrderChanged(object? sender, EventArgs e)
	{
		await _viewModel.RefreshAsync();
	}
}
