using System.Text.Json;
using GagambaDex.Models;
using Microsoft.Maui.Storage;

namespace GagambaDex.Services;

public sealed record SeedingProgress(int Completed, int Total, string Status);

/// <summary>
/// Coordinates first-launch file I/O and SQLite seeding while storing the launch state in Preferences.
/// </summary>
public sealed class FirstLaunchService
{
	private const string IsFirstLaunchKey = "IsFirstLaunch";
	private const string SpeciesSeedFileName = "species.json";
	private readonly DatabaseService _databaseService;
	private readonly FileService _fileService;

	public FirstLaunchService(DatabaseService databaseService, FileService fileService)
	{
		_databaseService = databaseService;
		_fileService = fileService;
	}

	public async Task SeedIfNeededAsync(
		IProgress<SeedingProgress>? progress = null,
		CancellationToken cancellationToken = default)
	{
		var isFirstLaunch = Preferences.Default.Get(IsFirstLaunchKey, true);
		progress?.Report(new SeedingProgress(
			0,
			0,
			isFirstLaunch ? "Reading species data..." : "Checking species catalog..."));
		cancellationToken.ThrowIfCancellationRequested();

		var root = await _fileService.ReadPackageJsonAsync<JsonElement>(SpeciesSeedFileName);
		var species = ParseSpecies(root);
		if (species.Count == 0)
		{
			throw new InvalidOperationException(
				"species.json does not contain any species. Add the Philippine insect dataset before launching the app.");
		}

		progress?.Report(new SeedingProgress(0, species.Count, "Preparing species database..."));

		var insertProgress = new Progress<int>(completed =>
		{
			progress?.Report(new SeedingProgress(completed, species.Count, "Importing species..."));
		});

		cancellationToken.ThrowIfCancellationRequested();
		await _databaseService.SeedSpeciesAsync(species, insertProgress);
		Preferences.Default.Set(IsFirstLaunchKey, false);
		progress?.Report(new SeedingProgress(species.Count, species.Count, "Species database is ready."));
	}

	private static List<Species> ParseSpecies(JsonElement root)
	{
		var json = root.ValueKind switch
		{
			JsonValueKind.Array => root.GetRawText(),
			JsonValueKind.Object when root.TryGetProperty("species", out var speciesProperty)
				&& speciesProperty.ValueKind == JsonValueKind.Array => speciesProperty.GetRawText(),
			_ => throw new JsonException("species.json must contain an array or an object with a species array.")
		};

		return JsonSerializer.Deserialize<List<Species>>(
				   json,
				   new JsonSerializerOptions(JsonSerializerDefaults.Web))
			   ?? [];
	}
}
