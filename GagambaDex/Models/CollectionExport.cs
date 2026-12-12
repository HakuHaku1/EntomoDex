namespace GagambaDex.Models;

public sealed class CollectionExport
{
	public DateTime ExportedAtUtc { get; init; }

	public int DiscoveredSpeciesCount { get; init; }

	public int TotalSpeciesCount { get; init; }

	public IReadOnlyList<CollectionExportEntry> Captures { get; init; } = [];
}

public sealed class CollectionExportEntry
{
	public int CaptureId { get; init; }

	public int SpeciesId { get; init; }

	public string? Label { get; init; }

	public string? ScientificName { get; init; }

	public string? CommonName { get; init; }

	public string? PhotoPath { get; init; }

	public DateTime DateCaptured { get; init; }

	public string? LocationNote { get; init; }

	public double AiConfidence { get; init; }

	public bool IsManualEntry { get; init; }
}
