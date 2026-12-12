using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GagambaDex.Models;
using GagambaDex.Services;
using Microsoft.Maui.Networking;

namespace GagambaDex.ViewModels;

public partial class CollectionViewModel : ObservableObject
{
	private readonly DatabaseService _databaseService;
	private readonly FileService _fileService;
	private readonly RestApiService _restApiService;

	public CollectionViewModel(
		DatabaseService databaseService,
		FileService fileService,
		RestApiService restApiService)
	{
		_databaseService = databaseService;
		_fileService = fileService;
		_restApiService = restApiService;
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

	[ObservableProperty]
	private DateTime selectedDate = DateTime.Today;

	[ObservableProperty]
	private int remoteRecordId = 1;

	[ObservableProperty]
	private string remoteTitle = "GagambaDex collection";

	[ObservableProperty]
	private string remoteBody = "Share a summary of my local insect sightings.";

	[ObservableProperty]
	private string? restResponse;

	partial void OnSelectedDateChanged(DateTime value)
	{
		_ = LoadAsync();
	}

	partial void OnRemoteRecordIdChanged(int value)
	{
		if (value < 1)
		{
			RemoteRecordId = 1;
		}
		else if (value > 100)
		{
			RemoteRecordId = 100;
		}
	}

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
			var sightingsOnSelectedDate = captures.Count(item => item.DateCaptured.Date == SelectedDate.Date);
			RemoteBody = captures.Count == 0
				? "A GagambaDex user has not recorded any sightings yet."
				: $"My GagambaDex collection contains {captures.Count} sightings; {sightingsOnSelectedDate} were recorded on {SelectedDate:MMMM d, yyyy}.";
			var capturesForDate = captures
				.Where(capture => capture.DateCaptured.Date == SelectedDate.Date)
				.ToList();

			Captures.Clear();
			foreach (var capture in capturesForDate)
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

	private bool IsInternetAvailable()
	{
		if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
		{
			return true;
		}

		RestResponse = "Offline: internet access is required for REST operations.";
		ErrorMessage = "No internet connection.";
		return false;
	}

	[RelayCommand]
	private async Task RestGetAsync()
	{
		if (!IsInternetAvailable()) return;
		try
		{
			IsBusy = true;
			ErrorMessage = null;
			var record = await _restApiService.GetAsync(RemoteRecordId);
			RemoteTitle = record.Title;
			RemoteBody = record.Body;
			RestResponse = $"GET succeeded: #{record.Id} - {record.Title}";
		}
		catch (Exception exception)
		{
			RestResponse = $"GET failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	[RelayCommand]
	private async Task RestPostAsync()
	{
		if (!IsInternetAvailable()) return;
		try
		{
			IsBusy = true;
			ErrorMessage = null;
			var record = await _restApiService.PostAsync(new RestPost(
				1,
				0,
				string.IsNullOrWhiteSpace(RemoteTitle) ? "GagambaDex collection" : RemoteTitle,
				string.IsNullOrWhiteSpace(RemoteBody)
					? $"My GagambaDex collection contains {Captures.Count} sightings."
					: RemoteBody));
			RemoteRecordId = 1;
			RestResponse = $"POST succeeded: created record #{record.Id}";
		}
		catch (Exception exception)
		{
			RestResponse = $"POST failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	[RelayCommand]
	private async Task RestPutAsync()
	{
		if (!IsInternetAvailable()) return;
		try
		{
			IsBusy = true;
			ErrorMessage = null;
			var record = await _restApiService.PutAsync(
				RemoteRecordId,
				new RestPost(
					1,
					RemoteRecordId,
					string.IsNullOrWhiteSpace(RemoteTitle) ? "GagambaDex collection" : RemoteTitle,
					RemoteBody));
			RestResponse = $"PUT succeeded: updated record #{record.Id}";
		}
		catch (Exception exception)
		{
			RestResponse = $"PUT failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	[RelayCommand]
	private async Task RestDeleteAsync()
	{
		if (!IsInternetAvailable()) return;
		try
		{
			IsBusy = true;
			ErrorMessage = null;
			await _restApiService.DeleteAsync(RemoteRecordId);
			RestResponse = $"DELETE succeeded: removed record #{RemoteRecordId}";
		}
		catch (Exception exception)
		{
			RestResponse = $"DELETE failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	private async Task<CollectionExport> CreateExportAsync()
	{
		var species = await _databaseService.GetAllSpeciesAsync();
		var captures = await _databaseService.GetAllCapturesAsync();
		var speciesById = species.ToDictionary(item => item.Id);
		return new CollectionExport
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
	}

	[RelayCommand]
	private async Task UploadExportAsync()
	{
		if (!IsInternetAvailable()) return;
		try
		{
			IsBusy = true;
			ErrorMessage = null;
			var export = await CreateExportAsync();
			var path = await _fileService.ExportCollectionAsync(export);
			var uploadId = await _restApiService.UploadCollectionAsync(export);
			RestResponse = uploadId > 0
				? $"Collection export uploaded as record #{uploadId}: {export.Captures.Count} sightings. Local copy: {Path.GetFileName(path)}"
				: $"Collection export uploaded: {export.Captures.Count} sightings. Local copy: {Path.GetFileName(path)}";
		}
		catch (Exception exception)
		{
			RestResponse = $"Export upload failed: {exception.Message}";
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
			var export = await CreateExportAsync();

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
