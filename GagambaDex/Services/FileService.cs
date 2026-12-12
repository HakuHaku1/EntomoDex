using System.Text.Json;
using GagambaDex.Models;

namespace GagambaDex.Services;

/// <summary>
/// Uses file I/O for reading packaged assets and writing application data such as photos and JSON exports.
/// </summary>
public sealed class FileService
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
	{
		WriteIndented = true
	};

	public async Task<string> ReadPackageTextAsync(string fileName)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

		await using var stream = await FileSystem.OpenAppPackageFileAsync(fileName);
		using var reader = new StreamReader(stream);
		return await reader.ReadToEndAsync();
	}

	public async Task<T?> ReadPackageJsonAsync<T>(string fileName)
	{
		var json = await ReadPackageTextAsync(fileName);
		return JsonSerializer.Deserialize<T>(json, JsonOptions);
	}

	public async Task<string> SaveFileAsync(
		Stream source,
		string fileName,
		bool overwrite = true,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(source);
		ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

		var path = Path.Combine(FileSystem.AppDataDirectory, fileName);
		var directory = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}

		var mode = overwrite ? FileMode.Create : FileMode.CreateNew;
		await using var destination = new FileStream(
			path,
			mode,
			FileAccess.Write,
			FileShare.None,
			bufferSize: 81920,
			useAsync: true);
		await source.CopyToAsync(destination, cancellationToken);
		return path;
	}

	public async Task<string> SavePhotoAsync(
		string sourcePath,
		string? fileName = null,
		CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

		var targetFileName = string.IsNullOrWhiteSpace(fileName)
			? $"capture_{DateTime.UtcNow:yyyyMMdd_HHmmssfff}{Path.GetExtension(sourcePath)}"
			: fileName;

		await using var source = new FileStream(
			sourcePath,
			FileMode.Open,
			FileAccess.Read,
			FileShare.Read,
			bufferSize: 81920,
			useAsync: true);
		return await SaveFileAsync(source, Path.Combine("captures", targetFileName), cancellationToken: cancellationToken);
	}

	public async Task<string> WriteJsonAsync<T>(
		string fileName,
		T value,
		CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

		var json = JsonSerializer.Serialize(value, JsonOptions);
		await using var source = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
		return await SaveFileAsync(source, fileName, cancellationToken: cancellationToken);
	}

	public Task<string> ExportCollectionAsync(
		CollectionExport export,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(export);
		var fileName = $"kakambadex_collection_{DateTime.Now:yyyyMMdd_HHmmss}.json";
		return WriteJsonAsync(fileName, export, cancellationToken);
	}
}
