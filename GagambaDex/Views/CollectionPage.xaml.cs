using GagambaDex.ViewModels;

namespace GagambaDex.Views;

public partial class CollectionPage : ContentPage
{
	private readonly CollectionViewModel _viewModel;

	public CollectionPage(CollectionViewModel viewModel)
	{
		InitializeComponent();
		_viewModel = viewModel;
		BindingContext = viewModel;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		await _viewModel.LoadAsync();
	}
}
