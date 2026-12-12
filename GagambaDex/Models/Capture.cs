using SQLite;

namespace GagambaDex.Models;

[Table("Captures")]
public sealed class Capture
{
	[PrimaryKey, AutoIncrement]
	public int Id { get; set; }

	[Indexed]
	public int SpeciesId { get; set; }

	public string? PhotoPath { get; set; }

	public DateTime DateCaptured { get; set; }

	public string? LocationNote { get; set; }

	public double AiConfidence { get; set; }

	public bool IsManualEntry { get; set; }
}
