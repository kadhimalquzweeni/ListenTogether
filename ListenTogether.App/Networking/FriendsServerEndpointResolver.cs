using System.IO;
using System.Net.Http;

namespace ListenTogether.App.Networking;

/// <summary>Uses the local home-server endpoint when it is running on this PC.</summary>
public sealed class FriendsServerEndpointResolver(HttpClient? httpClient = null)
{
    private static readonly Uri LocalServerUri = new("http://127.0.0.1:5000/");
    private readonly HttpClient _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(2) };

    public async Task<Uri> ResolveAsync(Uri configuredServerUri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuredServerUri);

        try
        {
            using var response = await _httpClient.GetAsync(
                new Uri(LocalServerUri, "healthz"), HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode)
                return LocalServerUri;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException or IOException)
        {
            // No local home server is running; use the configured remote server.
        }

        return configuredServerUri;
    }
}
