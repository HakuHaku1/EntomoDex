using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GagambaDex.Models;
using GagambaDex.Services;

namespace GagambaDex.ViewModels;

public partial class ScanViewModel : ObservableObject
{
	private readonly InsectClassifierService _classifierService;
	private readonly FileService _fileService;
	private readonly DatabaseService _databaseService;
	private readonly SettingsService _settingsService;

	public ScanViewModel(
		InsectClassifierService classifierService,
		FileService fileService,
		DatabaseService databaseService,
		SettingsService settingsService)
	{
		_classifierService = classifierService;
		_fileService = fileService;
		_databaseService = databaseService;
		_settingsService = settingsService;
	}

	public ObservableCollection<PredictionResult> Predictions { get; } = [];

	[ObservableProperty]
	private string? photoPath;

	[ObservableProperty]
	private PredictionResult? selectedPrediction;

	[ObservableProperty]
	private string locationNote = string.Empty;

	[ObservableProperty]
	private bool isBusy;

	[ObservableProperty]
	private string? errorMessage;

	[ObservableProperty]
	private string statusMessage = "Capture an insect to identify it.";

	[ObservableProperty]
	private bool hasLowConfidence;

	[RelayCommand]
	private async Task CapturePhotoAsync()
	{
		if (IsBusy)
		{
			return;
		}

		if (!MediaPicker.Default.IsCaptureSupported)
		{
			ErrorMessage = "Camera capture is not supported on this device.";
			return;
		}

		try
		{
			IsBusy = true;
			ErrorMessage = null;
			var photo = await MediaPicker.Default.CapturePhotoAsync();
			if (photo is not null)
			{
				await SaveAndClassifyPhotoAsync(photo);
			}
		}
		catch (Exception exception)
		{
			ErrorMessage = exception.Message;
			StatusMessage = "Capture failed.";
		}
		finally
		{
			IsBusy = false;
		}
	}

	[RelayCommand]
	private async Task PickPhotoAsync()
	{
		if (IsBusy)
		{
			return;
		}

		try
		{
			IsBusy = true;
			ErrorMessage = null;
			var photo = await MediaPicker.Default.PickPhotoAsync(new MediaPickerOptions
			{
				Title = "Choose an insect photo"
			});
			if (photo is not null)
			{
				await SaveAndClassifyPhotoAsync(photo);
			}
		}
		catch (Exception exception)
		{
			ErrorMessage = exception.Message;
			StatusMessage = "Image selection failed.";
		}
		finally
		{
			IsBusy = false;
		}
	}

	private async Task SaveAndClassifyPhotoAsync(FileResult photo)
	{
		await using var stream = await photo.OpenReadAsync();
		var extension = Path.GetExtension(photo.FileName);
		if (string.IsNullOrWhiteSpace(extension))
		{
			extension = ".jpg";
		}

		var fileName = $"capture_{DateTime.UtcNow:yyyyMMdd_HHmmssfff}{extension}";
		PhotoPath = await _fileService.SaveFileAsync(
			stream,
			Path.Combine("captures", fileName));
		await ClassifySavedPhotoAsync();
	}

	[RelayCommand]
	private async Task SaveSelectedAsync()
	{
		if (SelectedPrediction is null)
		{
			ErrorMessage = "Select a prediction first.";
			return;
		}

		var species = await _databaseService.GetSpeciesByLabelAsync(SelectedPrediction.Label);
		if (species is null)
		{
			ErrorMessage = "The selected prediction is not in the local species database.";
			return;
		}

		await SaveCaptureAsync(species.Id, SelectedPrediction.Confidence, false);
	}

	[RelayCommand]
	private async Task AddSightingAsync()
	{
		await SaveCaptureAsync(0, 0, true);
	}

	private async Task ClassifySavedPhotoAsync()
	{
		Predictions.Clear();
		SelectedPrediction = null;
		HasLowConfidence = false;

		try
		{
			await using var imageStream = File.OpenRead(PhotoPath!);
			var predictions = await _classifierService.ClassifyAsync(imageStream, 3);
			var index = 0;
			foreach (var prediction in predictions)
			{
				prediction.IsLikelyMatch = index == 0
					&& prediction.Confidence >= _settingsService.ConfidenceThreshold;
				Predictions.Add(prediction);
				index++;
			}

			// The top prediction is below the confidence threshold, so treat it as no
			// confident match (e.g. a blurry photo or something that is not a known insect).
			HasLowConfidence = Predictions.Count > 0 && !Predictions[0].IsLikelyMatch;

			StatusMessage = Predictions.Count == 0
				? "No predictions were returned."
				: HasLowConfidence
					? "No confident match. This may not be a known insect — you can save it as an unknown sighting."
					: "Choose the correct prediction or add an unknown sighting.";
		}
		catch (ClassifierException exception)
		{
			ErrorMessage = exception.Message;
			StatusMessage = "Photo ready. Automatic identification is unavailable; you can save this as an unknown sighting.";
		}
	}

	private async Task SaveCaptureAsync(int speciesId, double confidence, bool isManualEntry)
	{
		try
		{
			IsBusy = true;
			ErrorMessage = null;
			await _databaseService.AddCaptureAndMarkDiscoveredAsync(new Capture
			{
				SpeciesId = speciesId,
				PhotoPath = PhotoPath,
				DateCaptured = DateTime.Now,
				LocationNote = string.IsNullOrWhiteSpace(LocationNote) ? null : LocationNote.Trim(),
				AiConfidence = confidence,
				IsManualEntry = isManualEntry
			});

			StatusMessage = "Sighting saved to your collection.";
			Predictions.Clear();
			SelectedPrediction = null;
			HasLowConfidence = false;
			PhotoPath = null;
			LocationNote = string.Empty;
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
