using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GagambaDex.Services;

namespace GagambaDex.ViewModels;

public partial class LoadingViewModel : ObservableObject
{
	private readonly FirstLaunchService _firstLaunchService;
	private bool _hasStarted;

	public LoadingViewModel(FirstLaunchService firstLaunchService)
	{
		_firstLaunchService = firstLaunchService;
	}

	[ObservableProperty]
	private double progress;

	[ObservableProperty]
	private string status = "Preparing GagambaDex...";

	[ObservableProperty]
	private bool isBusy;

	[ObservableProperty]
	private string? errorMessage;

	[ObservableProperty]
	private bool hasError;

	public event EventHandler? InitializationCompleted;

	[RelayCommand]
	private async Task LoadAsync()
	{
		if (_hasStarted && !HasError)
		{
			return;
		}

		_hasStarted = true;
		IsBusy = true;
		HasError = false;
		ErrorMessage = null;

		try
		{
			var progressReporter = new Progress<SeedingProgress>(UpdateProgress);
			await _firstLaunchService.SeedIfNeededAsync(progressReporter);
			Progress = 1;
			Status = "Ready.";
			InitializationCompleted?.Invoke(this, EventArgs.Empty);
		}
		catch (Exception exception)
		{
			HasError = true;
			ErrorMessage = $"The species database could not be prepared. {exception.Message}";
			Status = "Setup could not be completed.";
		}
		finally
		{
			IsBusy = false;
		}
	}

	private void UpdateProgress(SeedingProgress seedingProgress)
	{
		Status = seedingProgress.Status;
		Progress = seedingProgress.Total == 0
			? 0
			: (double)seedingProgress.Completed / seedingProgress.Total;
	}
}
