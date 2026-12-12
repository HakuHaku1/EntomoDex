namespace GagambaDex.Models;

public sealed class PredictionResult
{
	public string Label { get; init; } = string.Empty;

	public string ScientificName { get; init; } = string.Empty;

	public string? CommonName { get; init; }

	public string? Order { get; init; }

	public string? Family { get; init; }

	public double Confidence { get; init; }

	public bool IsLikelyMatch { get; set; }
}
