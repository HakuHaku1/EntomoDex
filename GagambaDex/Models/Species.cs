using SQLite;

namespace GagambaDex.Models;

[Table("Species")]
public sealed class Species
{
	[PrimaryKey, AutoIncrement]
	public int Id { get; set; }

	[NotNull]
	public string Label { get; set; } = string.Empty;

	public string ScientificName { get; set; } = string.Empty;

	public string? CommonName { get; set; }

	public string? LocalName { get; set; }

	[NotNull]
	public string Order { get; set; } = string.Empty;

	public string? Family { get; set; }

	public string? Habitat { get; set; }

	public string? Description { get; set; }

	public string? DangerLevel { get; set; }

	public bool IsDiscovered { get; set; }
}
