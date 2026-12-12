using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GagambaDex.Services;

namespace GagambaDex.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
	private readonly SettingsService _settingsService;

	public SettingsViewModel(SettingsService settingsService)
	{
		_settingsService = settingsService;
		TrainerName = settingsService.TrainerName;
		DarkMode = settingsService.DarkMode;
		SortOrder = settingsService.SortOrder;
		ShowLockedEntries = settingsService.ShowLockedEntries;
		IncludeLocationInExports = settingsService.IncludeLocationInExports;
		ConfidenceThreshold = settingsService.ConfidenceThreshold;
	}

	public IReadOnlyList<string> SortOrderOptions => SettingsService.SortOrderOptions;

	[ObservableProperty]
	private string trainerName = SettingsService.DefaultTrainerName;

	[ObservableProperty]
	private bool darkMode;

	[ObservableProperty]
	private string sortOrder = SettingsService.DefaultSortOrder;

	[ObservableProperty]
	private bool showLockedEntries = true;

	[ObservableProperty]
	private bool includeLocationInExports = true;

	[ObservableProperty]
	private double confidenceThreshold = SettingsService.DefaultConfidenceThreshold;

	[ObservableProperty]
	private string? saveStatus;

	partial void OnDarkModeChanged(bool value)
	{
		SettingsService.ApplyTheme(value);
	}

	[RelayCommand]
	private void Save()
	{
		_settingsService.Save(
			TrainerName,
			DarkMode,
			SortOrder,
			ShowLockedEntries,
			IncludeLocationInExports,
			ConfidenceThreshold);

		SaveStatus = "Settings saved.";
	}
}
