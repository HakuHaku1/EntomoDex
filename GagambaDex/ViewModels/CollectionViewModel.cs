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
	private readonly SettingsService _settingsService;

	public CollectionViewModel(
		DatabaseService databaseService,
		FileService fileService,
		RestApiService restApiService,
		SettingsService settingsService)
	{
		_databaseService = databaseService;
		_fileService = fileService;
		_restApiService = restApiService;
		_settingsService = settingsService;
	}

	public ObservableCollection<CollectionCaptureItem> Captures { get; } = [];

	public ObservableCollection<OrderBreakdown> OrderBreakdown { get; } = [];

	public bool IncludeLocationInExports => _settingsService.IncludeLocationInExports;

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
	private CollectionCaptureItem? selectedCapture;

	[ObservableProperty]
	private bool hasSelectedCapture;

	[ObservableProperty]
	private string journalTitle = "Field journal entry";

	[ObservableProperty]
	private string journalNotes = "Add notes about this sighting.";

	[ObservableProperty]
	private string? restResponse;

	[ObservableProperty]
	private int nameRecordId = 1;

	[ObservableProperty]
	private string nameRecord = "EntomoDex Observer";

	[ObservableProperty]
	private string? nameCrudResponse;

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

	partial void OnSelectedCaptureChanged(CollectionCaptureItem? value)
	{
		HasSelectedCapture = value is not null;
		if (value is null)
		{
			return;
		}

		JournalTitle = $"Sighting: {value.DisplayName}";
		JournalNotes = string.IsNullOrWhiteSpace(value.Capture.LocationNote)
			? "Add field notes about this sighting."
			: value.Capture.LocationNote;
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

			SelectedCapture = Captures.FirstOrDefault();
			if (SelectedCapture is null)
			{
				JournalTitle = "Field journal entry";
				JournalNotes = "Add notes about a sighting from your collection.";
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
	private async Task SaveSightingNotesAsync()
	{
		if (SelectedCapture is null)
		{
			StatusMessage = "Select a saved sighting first.";
			return;
		}

		try
		{
			IsBusy = true;
			ErrorMessage = null;
			SelectedCapture.Capture.LocationNote = JournalNotes.Trim();
			await _databaseService.UpdateCaptureAsync(SelectedCapture.Capture);
			StatusMessage = $"Field notes saved for {SelectedCapture.DisplayName}.";
			await LoadAsync();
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
	private async Task DeleteSightingAsync()
	{
		if (SelectedCapture is null)
		{
			StatusMessage = "Select a saved sighting first.";
			return;
		}

		var confirmed = await Shell.Current.DisplayAlert(
			"Delete sighting?",
			$"Permanently remove the local sighting \"{SelectedCapture.DisplayName}\" from your collection?",
			"Delete",
			"Cancel");
		if (!confirmed)
		{
			return;
		}

		try
		{
			IsBusy = true;
			ErrorMessage = null;
			await _databaseService.DeleteCaptureAsync(SelectedCapture.Capture);
			StatusMessage = "Sighting deleted from your collection.";
			await LoadAsync();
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
		NameCrudResponse = "Offline: connect to the internet to use name-record CRUD.";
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
			JournalTitle = record.Title;
			JournalNotes = record.Body;
			RestResponse = $"Journal entry #{record.Id} loaded: {record.Title}";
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
				string.IsNullOrWhiteSpace(JournalTitle) ? "Field journal entry" : JournalTitle.Trim(),
				BuildJournalBody()));
			RemoteRecordId = record.Id is >= 1 and <= 100 ? record.Id : RemoteRecordId;
			RestResponse = $"Journal entry submitted (demo API response ID: {record.Id}).";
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
					string.IsNullOrWhiteSpace(JournalTitle) ? "Field journal entry" : JournalTitle.Trim(),
					BuildJournalBody()));
			RestResponse = $"Journal entry #{record.Id} updated (demo API).";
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
			var confirmed = await Shell.Current.DisplayAlert(
				"Delete journal entry?",
				$"Send a request to delete demo journal entry #{RemoteRecordId}? This will not delete your local sighting.",
				"Delete",
				"Cancel");
			if (!confirmed)
			{
				return;
			}

			await _restApiService.DeleteAsync(RemoteRecordId);
			RestResponse = $"Delete request sent for journal entry #{RemoteRecordId} (demo API).";
		}
		catch (Exception exception)
		{
			RestResponse = $"DELETE failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	[RelayCommand]
	private async Task GetNameAsync()
	{
		if (!IsInternetAvailable()) return;
		try
		{
			IsBusy = true;
			var result = await _restApiService.GetNameAsync(NameRecordId);
			NameRecord = result.Name;
			NameCrudResponse = $"GET succeeded: loaded name record #{result.Id}.";
		}
		catch (Exception exception)
		{
			NameCrudResponse = $"GET failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	[RelayCommand]
	private async Task CreateNameAsync()
	{
		if (!IsInternetAvailable()) return;
		if (string.IsNullOrWhiteSpace(NameRecord))
		{
			NameCrudResponse = "Enter a name before creating a record.";
			return;
		}
		try
		{
			IsBusy = true;
			var result = await _restApiService.CreateNameAsync(NameRecord.Trim());
			NameRecordId = result.Id is >= 1 and <= 10 ? result.Id : NameRecordId;
			NameCrudResponse = $"POST succeeded: created name record #{result.Id}.";
		}
		catch (Exception exception)
		{
			NameCrudResponse = $"POST failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	[RelayCommand]
	private async Task UpdateNameAsync()
	{
		if (!IsInternetAvailable()) return;
		if (string.IsNullOrWhiteSpace(NameRecord))
		{
			NameCrudResponse = "Enter a name before updating the record.";
			return;
		}
		try
		{
			IsBusy = true;
			var result = await _restApiService.UpdateNameAsync(NameRecordId, NameRecord.Trim());
			NameCrudResponse = $"PUT succeeded: updated name record #{result.Id}.";
		}
		catch (Exception exception)
		{
			NameCrudResponse = $"PUT failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	[RelayCommand]
	private async Task DeleteNameAsync()
	{
		if (!IsInternetAvailable()) return;
		var confirmed = await Shell.Current.DisplayAlert(
			"Delete name record?",
			$"Send a request to delete name record #{NameRecordId}?",
			"Delete",
			"Cancel");
		if (!confirmed) return;
		try
		{
			IsBusy = true;
			await _restApiService.DeleteNameAsync(NameRecordId);
			NameCrudResponse = $"DELETE succeeded for name record #{NameRecordId}.";
		}
		catch (Exception exception)
		{
			NameCrudResponse = $"DELETE failed: {exception.Message}";
		}
		finally { IsBusy = false; }
	}

	private string BuildJournalBody()
	{
		var capture = SelectedCapture?.Capture;
		var sightingDetails = capture is null
			? "No local sighting linked."
			: $"Species: {SelectedCapture!.DisplayName}; Date: {capture.DateCaptured:g}; Location: {capture.LocationNote ?? "Not provided"}; Confidence: {capture.AiConfidence:P0}.";
		return $"{sightingDetails}{Environment.NewLine}{Environment.NewLine}Field notes: {JournalNotes.Trim()}";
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
					LocationNote = IncludeLocationInExports ? capture.LocationNote : null,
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
