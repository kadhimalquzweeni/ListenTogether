using System.Net;
using ListenTogether.App.Networking;

namespace ListenTogether.Tests.Networking;

public sealed class FriendsServerEndpointResolverTests
{
    [Fact]
    public async Task ResolveAsync_UsesLocalEndpoint_WhenLocalServerIsHealthy()
    {
        using var client = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        var resolver = new FriendsServerEndpointResolver(client);
        var configured = new Uri("https://51.7.230.53/");

        var result = await resolver.ResolveAsync(configured);

        Assert.Equal(new Uri("http://127.0.0.1:5000/"), result);
    }

    [Fact]
    public async Task ResolveAsync_UsesConfiguredEndpoint_WhenLocalServerIsUnavailable()
    {
        using var client = new HttpClient(new StubHandler(_ => throw new HttpRequestException("Not running")));
        var resolver = new FriendsServerEndpointResolver(client);
        var configured = new Uri("https://51.7.230.53/");

        var result = await resolver.ResolveAsync(configured);

        Assert.Equal(configured, result);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(responseFactory(request));
    }
}
