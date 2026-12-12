namespace GagambaDex.Models;

public sealed class CollectionCaptureItem
{
	public Capture Capture { get; init; } = new();

	public Species? Species { get; init; }

	public string DisplayName => Species?.CommonName
		?? Species?.ScientificName
		?? (Capture.IsManualEntry ? "Unknown insect" : "Unmatched species");

	public string DisplayScientificName => Species?.ScientificName ?? "Manual sighting";

	public string ConfidenceText => Capture.IsManualEntry
		? "Manual entry"
		: $"{Capture.AiConfidence:P1}";
}
