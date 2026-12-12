using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GagambaDex.Models;
using GagambaDex.Services;

namespace GagambaDex.ViewModels;

public partial class SpeciesDetailViewModel : ObservableObject
{
	private readonly DatabaseService _databaseService;

	public SpeciesDetailViewModel(DatabaseService databaseService)
	{
		_databaseService = databaseService;
	}

	public ObservableCollection<Capture> Captures { get; } = [];

	[ObservableProperty]
	private Species? species;

	[ObservableProperty]
	private string description = "No description yet";

	[ObservableProperty]
	private bool isLoading;

	public async Task LoadAsync(int speciesId)
	{
		IsLoading = true;
		try
		{
			Species = await _databaseService.GetSpeciesByIdAsync(speciesId);
			Description = string.IsNullOrWhiteSpace(Species?.Description)
				? "No description yet"
				: Species.Description;

			Captures.Clear();
			if (Species is not null)
			{
				foreach (var capture in await _databaseService.GetCapturesForSpeciesAsync(speciesId))
				{
					Captures.Add(capture);
				}
			}
		}
		finally
		{
			IsLoading = false;
		}
	}
}
