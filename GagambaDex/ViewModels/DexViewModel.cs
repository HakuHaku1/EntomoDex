using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GagambaDex.Models;
using GagambaDex.Services;

namespace GagambaDex.ViewModels;

public partial class DexViewModel : ObservableObject
{
	private const int PageSize = 40;
	private readonly DatabaseService _databaseService;
	private readonly SettingsService _settingsService;
	private int _skip;
	private bool _initialized;

	public DexViewModel(DatabaseService databaseService, SettingsService settingsService)
	{
		_databaseService = databaseService;
		_settingsService = settingsService;
	}

	public ObservableCollection<SpeciesListItem> Species { get; } = [];

	public IReadOnlyList<string> OrderOptions { get; private set; } = ["All Orders"];

	[ObservableProperty]
	private string searchText = string.Empty;

	[ObservableProperty]
	private string selectedOrder = "All Orders";

	[ObservableProperty]
	private bool isLoading;

	[ObservableProperty]
	private bool hasMoreItems = true;

	[ObservableProperty]
	private string? errorMessage;

	public async Task InitializeAsync()
	{
		if (_initialized)
		{
			return;
		}

		OrderOptions = ["All Orders", .. await _databaseService.GetOrdersAsync()];
		OnPropertyChanged(nameof(OrderOptions));
		await RefreshAsync();
		_initialized = true;
	}

	public async Task RefreshAsync()
	{
		if (IsLoading)
		{
			return;
		}

		IsLoading = true;
		ErrorMessage = null;
		try
		{
			_skip = 0;
			HasMoreItems = true;
			Species.Clear();
			await LoadPageAsync();
		}
		catch (Exception exception)
		{
			ErrorMessage = exception.Message;
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	private async Task LoadMoreAsync()
	{
		if (IsLoading || !HasMoreItems)
		{
			return;
		}

		IsLoading = true;
		try
		{
			await LoadPageAsync();
		}
		catch (Exception exception)
		{
			ErrorMessage = exception.Message;
		}
		finally
		{
			IsLoading = false;
		}
	}

	[RelayCommand]
	private async Task OpenSpeciesAsync(SpeciesListItem? item)
	{
		if (item is null)
		{
			return;
		}

		await Shell.Current.GoToAsync("SpeciesDetailPage", new Dictionary<string, object>
		{
			["SpeciesId"] = item.Id
		});
	}

	private async Task LoadPageAsync()
	{
		var orderFilter = SelectedOrder == "All Orders" ? null : SelectedOrder;
		bool? discoveredFilter = _settingsService.ShowLockedEntries ? null : true;
		var page = await _databaseService.GetSpeciesPageAsync(
			_skip,
			PageSize,
			SearchText,
			_settingsService.SortOrder,
			discoveredFilter,
			orderFilter);

		foreach (var species in page)
		{
			Species.Add(new SpeciesListItem(species));
		}

		_skip += page.Count;
		HasMoreItems = page.Count == PageSize;
	}
}
