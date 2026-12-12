namespace GagambaDex.Models;

public sealed class SpeciesListItem
{
	public SpeciesListItem(Species species)
	{
		Id = species.Id;
		ScientificName = species.ScientificName;
		CommonName = species.CommonName;
		LocalName = species.LocalName;
		Order = species.Order;
		IsDiscovered = species.IsDiscovered;
		DisplayName = species.IsDiscovered
			? species.CommonName ?? species.ScientificName
			: "???";
		DisplayScientificName = species.IsDiscovered
			? species.ScientificName
			: "Unknown species";
	}

	public int Id { get; }

	public string DisplayName { get; }

	public string DisplayScientificName { get; }

	public string ScientificName { get; }

	public string? CommonName { get; }

	public string? LocalName { get; }

	public string Order { get; }

	public bool IsDiscovered { get; }
}
