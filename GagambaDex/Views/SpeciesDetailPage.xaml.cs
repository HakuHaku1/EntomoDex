using GagambaDex.ViewModels;

namespace GagambaDex.Views;

public partial class SpeciesDetailPage : ContentPage, IQueryAttributable
{
	private readonly SpeciesDetailViewModel _viewModel;

	public SpeciesDetailPage(SpeciesDetailViewModel viewModel)
	{
		InitializeComponent();
		_viewModel = viewModel;
		BindingContext = viewModel;
	}

	public async void ApplyQueryAttributes(IDictionary<string, object> query)
	{
		if (query.TryGetValue("SpeciesId", out var value)
			&& value is int speciesId)
		{
			await _viewModel.LoadAsync(speciesId);
		}
	}
}
