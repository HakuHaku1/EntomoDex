using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GagambaDex.Models;
using GagambaDex.Services;

namespace GagambaDex.ViewModels;

public partial class CollectionViewModel : ObservableObject
{
	private readonly DatabaseService _databaseService;
	private readonly FileService _fileService;

	public CollectionViewModel(DatabaseService databaseService, FileService fileService)
	{
		_databaseService = databaseService;
		_fileService = fileService;
	}

	public ObservableCollection<CollectionCaptureItem> Captures { get; } = [];

	public ObservableCollection<OrderBreakdown> OrderBreakdown { get; } = [];

	[ObservableProperty]
	private string progressText = "0/0 discovered";

	[ObservableProperty]
	private bool isBusy;

	[ObservableProperty]
	private string? statusMessage;

	[ObservableProperty]
	private string? errorMessage;

	public async Task LoadAsync()
	{
		if (IsBusy)
		{
			return;
		}

		IsBusy = true;
		ErrorMessage = null;
		try
		{
			var species = await _databaseService.GetAllSpeciesAsync();
			var speciesById = species.ToDictionary(item => item.Id);
			var captures = await _databaseService.GetAllCapturesAsync();

			Captures.Clear();
			foreach (var capture in captures)
			{
				speciesById.TryGetValue(capture.SpeciesId, out var captureSpecies);
				Captures.Add(new CollectionCaptureItem
				{
					Capture = capture,
					Species = captureSpecies
				});
			}

			var discoveredCount = species.Count(item => item.IsDiscovered);
			ProgressText = $"{discoveredCount}/{species.Count} discovered";
			OrderBreakdown.Clear();
			foreach (var breakdown in await _databaseService.GetOrderBreakdownAsync())
			{
				OrderBreakdown.Add(breakdown);
			}
		}
		catch (Exception exception)
		{
			ErrorMessage = exception.Message;
		}
		finally
		{
			IsBusy = false;
		}
	}

	[RelayCommand]
	private async Task ExportAsync()
	{
		try
		{
			IsBusy = true;
			var species = await _databaseService.GetAllSpeciesAsync();
			var captures = await _databaseService.GetAllCapturesAsync();
			var speciesById = species.ToDictionary(item => item.Id);
			var export = new CollectionExport
			{
				ExportedAtUtc = DateTime.UtcNow,
				DiscoveredSpeciesCount = species.Count(item => item.IsDiscovered),
				TotalSpeciesCount = species.Count,
				Captures = captures.Select(capture =>
				{
					speciesById.TryGetValue(capture.SpeciesId, out var captureSpecies);
					return new CollectionExportEntry
					{
						CaptureId = capture.Id,
						SpeciesId = capture.SpeciesId,
						Label = captureSpecies?.Label,
						ScientificName = captureSpecies?.ScientificName,
						CommonName = captureSpecies?.CommonName,
						PhotoPath = capture.PhotoPath,
						DateCaptured = capture.DateCaptured,
						LocationNote = capture.LocationNote,
						AiConfidence = capture.AiConfidence,
						IsManualEntry = capture.IsManualEntry
					};
				}).ToList()
			};

			var path = await _fileService.ExportCollectionAsync(export);
			StatusMessage = $"Collection exported to {path}";
		}
		catch (Exception exception)
		{
			ErrorMessage = exception.Message;
		}
		finally
		{
			IsBusy = false;
		}
	}
}
