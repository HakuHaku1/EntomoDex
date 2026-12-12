using GagambaDex.Models;
using SQLite;

namespace GagambaDex.Services;

/// <summary>
/// Uses SQLite for species metadata, capture records, discovery state, indexes, and paged queries.
/// </summary>
public sealed class DatabaseService
{
	private const string DatabaseFileName = "kakambadex.db3";
	private readonly SQLiteAsyncConnection _connection;
	private readonly SemaphoreSlim _initializationLock = new(1, 1);
	private bool _initialized;

	public DatabaseService()
	{
		var databasePath = Path.Combine(FileSystem.AppDataDirectory, DatabaseFileName);
		_connection = new SQLiteAsyncConnection(databasePath);
	}

	public async Task<List<Species>> GetAllSpeciesAsync()
	{
		await InitializeAsync();
		return await _connection.Table<Species>()
			.OrderBy(species => species.ScientificName)
			.ToListAsync();
	}

	public async Task InitializeAsync()
	{
		if (_initialized)
		{
			return;
		}

		await _initializationLock.WaitAsync();
		try
		{
			if (_initialized)
			{
				return;
			}

			await _connection.CreateTableAsync<Species>();
			await _connection.CreateTableAsync<Capture>();
			await _connection.ExecuteAsync("CREATE INDEX IF NOT EXISTS IX_Species_Label ON Species (Label)");
			await _connection.ExecuteAsync("CREATE INDEX IF NOT EXISTS IX_Species_Order ON Species ([Order])");
			await _connection.ExecuteAsync("CREATE INDEX IF NOT EXISTS IX_Species_IsDiscovered ON Species (IsDiscovered)");
			_initialized = true;
		}
		finally
		{
			_initializationLock.Release();
		}
	}

	public async Task<int> AddSpeciesAsync(Species species)
	{
		ArgumentNullException.ThrowIfNull(species);
		await InitializeAsync();
		return await _connection.InsertAsync(species);
	}

	public async Task SeedSpeciesAsync(
		IReadOnlyList<Species> species,
		IProgress<int>? progress = null)
	{
		ArgumentNullException.ThrowIfNull(species);
		await InitializeAsync();

		await _connection.RunInTransactionAsync(connection =>
		{
			var existingLabels = connection.Table<Species>()
				.ToList()
				.Select(item => item.Label)
				.ToHashSet(StringComparer.Ordinal);

			for (var index = 0; index < species.Count; index++)
			{
				if (existingLabels.Add(species[index].Label))
				{
					connection.Insert(species[index]);
				}

				progress?.Report(index + 1);
			}
		});
	}

	public async Task<int> UpdateSpeciesAsync(Species species)
	{
		ArgumentNullException.ThrowIfNull(species);
		await InitializeAsync();
		return await _connection.UpdateAsync(species);
	}

	public async Task<int> DeleteSpeciesAsync(Species species)
	{
		ArgumentNullException.ThrowIfNull(species);
		await InitializeAsync();
		return await _connection.DeleteAsync(species);
	}

	public async Task<Species?> GetSpeciesByIdAsync(int id)
	{
		await InitializeAsync();
		return await _connection.Table<Species>()
			.Where(species => species.Id == id)
			.FirstOrDefaultAsync();
	}

	public async Task<Species?> GetSpeciesByLabelAsync(string label)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(label);
		await InitializeAsync();
		return await _connection.Table<Species>()
			.Where(species => species.Label == label)
			.FirstOrDefaultAsync();
	}

	public async Task<int> AddCaptureAsync(Capture capture)
	{
		ArgumentNullException.ThrowIfNull(capture);
		await InitializeAsync();
		return await _connection.InsertAsync(capture);
	}

	public async Task AddCaptureAndMarkDiscoveredAsync(Capture capture)
	{
		ArgumentNullException.ThrowIfNull(capture);
		await InitializeAsync();

		await _connection.RunInTransactionAsync(connection =>
		{
			connection.Insert(capture);
			if (capture.SpeciesId > 0)
			{
				connection.Execute("UPDATE Species SET IsDiscovered = 1 WHERE Id = ?", capture.SpeciesId);
			}
		});
	}

	public async Task<int> UpdateCaptureAsync(Capture capture)
	{
		ArgumentNullException.ThrowIfNull(capture);
		await InitializeAsync();
		return await _connection.UpdateAsync(capture);
	}

	public async Task<List<Capture>> GetAllCapturesAsync()
	{
		await InitializeAsync();
		return await _connection.Table<Capture>()
			.OrderByDescending(capture => capture.DateCaptured)
			.ToListAsync();
	}

	public async Task<List<string>> GetOrdersAsync()
	{
		await InitializeAsync();
		var rows = await _connection.QueryAsync<OrderBreakdown>(
			"SELECT [Order] AS [Order], COUNT(*) AS Count FROM Species GROUP BY [Order] ORDER BY [Order] COLLATE NOCASE");
		return rows.Select(row => row.Order).Where(order => !string.IsNullOrWhiteSpace(order)).ToList();
	}

	public async Task<List<OrderBreakdown>> GetOrderBreakdownAsync()
	{
		await InitializeAsync();
		return await _connection.QueryAsync<OrderBreakdown>(
			"SELECT [Order] AS [Order], COUNT(*) AS Count FROM Species WHERE IsDiscovered = 1 GROUP BY [Order] ORDER BY Count DESC, [Order] COLLATE NOCASE");
	}

	public async Task<int> DeleteCaptureAsync(Capture capture)
	{
		ArgumentNullException.ThrowIfNull(capture);
		await InitializeAsync();
		return await _connection.DeleteAsync(capture);
	}

	public async Task<Capture?> GetCaptureByIdAsync(int id)
	{
		await InitializeAsync();
		return await _connection.Table<Capture>()
			.Where(capture => capture.Id == id)
			.FirstOrDefaultAsync();
	}

	public async Task<List<Capture>> GetCapturesForSpeciesAsync(int speciesId)
	{
		await InitializeAsync();
		return await _connection.Table<Capture>()
			.Where(capture => capture.SpeciesId == speciesId)
			.OrderByDescending(capture => capture.DateCaptured)
			.ToListAsync();
	}

	public async Task<int> MarkSpeciesDiscoveredAsync(int speciesId, bool isDiscovered = true)
	{
		await InitializeAsync();
		return await _connection.ExecuteAsync(
			"UPDATE Species SET IsDiscovered = ? WHERE Id = ?",
			isDiscovered,
			speciesId);
	}

	public async Task<List<Species>> GetSpeciesPageAsync(
		int skip,
		int take,
		string? search = null,
		string? order = null,
		bool? isDiscovered = null,
		string? orderFilter = null)
	{
		if (skip < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(skip));
		}

		if (take <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(take));
		}

		await InitializeAsync();

		var conditions = new List<string>();
		var arguments = new List<object>();

		if (!string.IsNullOrWhiteSpace(search))
		{
			const string searchCondition = "(Label LIKE ? OR ScientificName LIKE ? OR CommonName LIKE ? OR LocalName LIKE ?)";
			var pattern = $"%{search.Trim()}%";
			conditions.Add(searchCondition);
			arguments.Add(pattern);
			arguments.Add(pattern);
			arguments.Add(pattern);
			arguments.Add(pattern);
		}

		if (isDiscovered.HasValue)
		{
			conditions.Add("IsDiscovered = ?");
			arguments.Add(isDiscovered.Value);
		}

		if (!string.IsNullOrWhiteSpace(orderFilter))
		{
			conditions.Add("[Order] = ?");
			arguments.Add(orderFilter.Trim());
		}

		var whereClause = conditions.Count == 0
			? string.Empty
			: $" WHERE {string.Join(" AND ", conditions)}";

		var orderClause = order?.Trim().ToLowerInvariant() switch
		{
			"name" or "scientificname" => "ScientificName COLLATE NOCASE ASC",
			"order" => "[Order] COLLATE NOCASE ASC, ScientificName COLLATE NOCASE ASC",
			"discovered" => "IsDiscovered DESC, ScientificName COLLATE NOCASE ASC",
			"label" => "Label COLLATE NOCASE ASC",
			_ => "Id ASC"
		};

		var sql = $"SELECT * FROM Species{whereClause} ORDER BY {orderClause} LIMIT ? OFFSET ?";
		arguments.Add(take);
		arguments.Add(skip);

		return await _connection.QueryAsync<Species>(sql, arguments.ToArray());
	}

	public async Task<int> GetSpeciesCountAsync(string? search = null, bool? isDiscovered = null)
	{
		await InitializeAsync();

		var conditions = new List<string>();
		var arguments = new List<object>();

		if (!string.IsNullOrWhiteSpace(search))
		{
			const string searchCondition = "(Label LIKE ? OR ScientificName LIKE ? OR CommonName LIKE ? OR LocalName LIKE ?)";
			var pattern = $"%{search.Trim()}%";
			conditions.Add(searchCondition);
			arguments.Add(pattern);
			arguments.Add(pattern);
			arguments.Add(pattern);
			arguments.Add(pattern);
		}

		if (isDiscovered.HasValue)
		{
			conditions.Add("IsDiscovered = ?");
			arguments.Add(isDiscovered.Value);
		}

		var whereClause = conditions.Count == 0
			? string.Empty
			: $" WHERE {string.Join(" AND ", conditions)}";

		return await _connection.ExecuteScalarAsync<int>(
			$"SELECT COUNT(*) FROM Species{whereClause}",
			arguments.ToArray());
	}

	public async Task<int> GetDiscoveredSpeciesCountAsync()
	{
		await InitializeAsync();
		return await _connection.ExecuteScalarAsync<int>(
			"SELECT COUNT(*) FROM Species WHERE IsDiscovered = 1");
	}
}
