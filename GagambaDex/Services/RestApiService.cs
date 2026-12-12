using System.Net.Http.Json;
using System.Text.Json;

namespace GagambaDex.Services;

public sealed record RestPost(int UserId, int Id, string Title, string Body);

/// <summary>
/// Demonstrates GET, POST, PUT, and DELETE against a public REST API.
/// </summary>
public sealed class RestApiService
{
	private static readonly Uri BaseUri = new("https://jsonplaceholder.typicode.com/");
	private readonly HttpClient _httpClient;

	public RestApiService()
		: this(new HttpClient())
	{
	}

	public RestApiService(HttpClient httpClient)
	{
		_httpClient = httpClient;
		_httpClient.BaseAddress = BaseUri;
		_httpClient.Timeout = TimeSpan.FromSeconds(20);
		_httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");
	}

	public async Task<RestName> GetNameAsync(int id, CancellationToken cancellationToken = default)
	{
		var name = await _httpClient.GetFromJsonAsync<RestName>(
			$"users/{id}",
			JsonSerializerOptions.Web,
			cancellationToken);
		return name ?? throw new InvalidDataException("The REST API returned an empty name record.");
	}

	public async Task<RestName> CreateNameAsync(string name, CancellationToken cancellationToken = default)
	{
		using var response = await _httpClient.PostAsJsonAsync("users", new { name }, cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<RestName>(JsonSerializerOptions.Web, cancellationToken)
			?? throw new InvalidDataException("The REST API returned an empty name record.");
	}

	public async Task<RestName> UpdateNameAsync(int id, string name, CancellationToken cancellationToken = default)
	{
		using var response = await _httpClient.PutAsJsonAsync($"users/{id}", new RestName(id, name), cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<RestName>(JsonSerializerOptions.Web, cancellationToken)
			?? throw new InvalidDataException("The REST API returned an empty name record.");
	}

	public async Task DeleteNameAsync(int id, CancellationToken cancellationToken = default)
	{
		using var response = await _httpClient.DeleteAsync($"users/{id}", cancellationToken);
		response.EnsureSuccessStatusCode();
	}

	public async Task<RestPost> GetAsync(int id, CancellationToken cancellationToken = default)
	{
		var post = await _httpClient.GetFromJsonAsync<RestPost>(
			$"posts/{id}",
			JsonSerializerOptions.Web,
			cancellationToken);

		return post ?? throw new InvalidDataException("The REST API returned an empty response.");
	}

	public async Task<RestPost> PostAsync(RestPost post, CancellationToken cancellationToken = default)
	{
		using var response = await _httpClient.PostAsJsonAsync("posts", post, cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<RestPost>(
			JsonSerializerOptions.Web,
			cancellationToken)
			?? throw new InvalidDataException("The REST API returned an empty POST response.");
	}

	public async Task<int> UploadCollectionAsync<T>(
		T export,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(export);
		using var response = await _httpClient.PostAsJsonAsync("posts", export, JsonSerializerOptions.Web, cancellationToken);
		response.EnsureSuccessStatusCode();

		var result = await response.Content.ReadFromJsonAsync<JsonElement>(
			JsonSerializerOptions.Web,
			cancellationToken);
		return result.TryGetProperty("id", out var idProperty) && idProperty.TryGetInt32(out var id)
			? id
			: 0;
	}

	public async Task<RestPost> PutAsync(int id, RestPost post, CancellationToken cancellationToken = default)
	{
		using var response = await _httpClient.PutAsJsonAsync($"posts/{id}", post, cancellationToken);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadFromJsonAsync<RestPost>(
			JsonSerializerOptions.Web,
			cancellationToken)
			?? throw new InvalidDataException("The REST API returned an empty PUT response.");
	}

	public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
	{
		using var response = await _httpClient.DeleteAsync($"posts/{id}", cancellationToken);
		response.EnsureSuccessStatusCode();
	}
}
