using Microsoft.Maui.Storage;

namespace GagambaDex.Services;

/// <summary>
/// Uses .NET MAUI Preferences for trainer settings, display settings, sorting, and AI confidence configuration.
/// </summary>
public sealed class SettingsService
{
	public const string DefaultTrainerName = "Trainer";
	public const string DefaultSortOrder = "ScientificName";
	public const double DefaultConfidenceThreshold = 0.50;
	public static readonly IReadOnlyList<string> SortOrderOptions =
		["ScientificName", "Order", "Label", "Discovered"];

	private const string TrainerNameKey = "TrainerName";
	private const string DarkModeKey = "DarkMode";
	private const string SortOrderKey = "SortOrder";
	private const string ShowLockedEntriesKey = "ShowLockedEntries";
	private const string IncludeLocationInExportsKey = "IncludeLocationInExports";
	private const string ConfidenceThresholdKey = "ConfidenceThreshold";

	public string TrainerName => Preferences.Default.Get(TrainerNameKey, DefaultTrainerName);

	public bool DarkMode => Preferences.Default.Get(DarkModeKey, false);

	public string SortOrder => Preferences.Default.Get(SortOrderKey, DefaultSortOrder);

	public bool ShowLockedEntries => Preferences.Default.Get(ShowLockedEntriesKey, true);

	public bool IncludeLocationInExports => Preferences.Default.Get(IncludeLocationInExportsKey, true);

	public double ConfidenceThreshold => Math.Clamp(
		Preferences.Default.Get(ConfidenceThresholdKey, DefaultConfidenceThreshold),
		0,
		1);

	public void Save(
		string? trainerName,
		bool darkMode,
		string? sortOrder,
		bool showLockedEntries,
		bool includeLocationInExports,
		double confidenceThreshold)
	{
		var normalizedTrainerName = string.IsNullOrWhiteSpace(trainerName)
			? DefaultTrainerName
			: trainerName.Trim();
		var normalizedSortOrder = SortOrderOptions.Contains(sortOrder ?? string.Empty)
			? sortOrder!
			: DefaultSortOrder;

		Preferences.Default.Set(TrainerNameKey, normalizedTrainerName);
		Preferences.Default.Set(DarkModeKey, darkMode);
		Preferences.Default.Set(SortOrderKey, normalizedSortOrder);
		Preferences.Default.Set(ShowLockedEntriesKey, showLockedEntries);
		Preferences.Default.Set(IncludeLocationInExportsKey, includeLocationInExports);
		Preferences.Default.Set(ConfidenceThresholdKey, Math.Clamp(confidenceThreshold, 0, 1));

		ApplyTheme(darkMode);
	}

	public void ApplyTheme()
	{
		ApplyTheme(DarkMode);
	}

	public static void ApplyTheme(bool darkMode)
	{
		Application.Current?.UserAppTheme = darkMode ? AppTheme.Dark : AppTheme.Light;
	}
}
