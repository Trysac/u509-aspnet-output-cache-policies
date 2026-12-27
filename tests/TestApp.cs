using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Trysac.AspnetOutputCachePolicies.Tests;

internal sealed record Reply(HttpStatusCode Status, string Body);

/// <summary>Counts how many times each handler ran.</summary>
internal sealed class Hits
{
    private readonly ConcurrentDictionary<string, int> _counts = new(StringComparer.Ordinal);

    public void Hit(string name) => _counts.AddOrUpdate(name, 1, static (_, count) => count + 1);

    public int Count(string name) => _counts.TryGetValue(name, out var count) ? count : 0;
}

internal static class Requests
{
    public static async Task<Reply> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        Action<HttpRequestMessage>? configure = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        configure?.Invoke(request);
        using var response = await client.SendAsync(request);
        return new Reply(response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    public static Task StartAsync(WebApplication app) => app.StartAsync();

    public static HttpClient ClientOf(IServiceProvider services)
    {
        return ((TestServer)services.GetRequiredService<IServer>()).CreateClient();
    }
}

/// <summary>A real ASP.NET Core pipeline (routing, fake authentication, output cache, endpoints) on the test host.</summary>
internal sealed class TestApp : IAsyncDisposable
{
    private readonly IHost _host;

    private TestApp(IHost host, HttpClient client, Hits hits, RecordingStore? store)
    {
        _host = host;
        Client = client;
        Hits = hits;
        Store = store;
    }

    public HttpClient Client { get; }

    public Hits Hits { get; }

    public RecordingStore? Store { get; }

    public IServiceProvider Services => _host.Services;

    public static async Task<TestApp> StartAsync(
        Action<CachePolicyBuilder> policies,
        Action<IEndpointRouteBuilder, Hits> endpoints,
        bool recordingStore = false)
    {
        var hits = new Hits();
        var store = recordingStore ? new RecordingStore() : null;
        var host = new HostBuilder()
            .ConfigureWebHost((IWebHostBuilder web) =>
            {
                web.UseTestServer();
                web.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddCachePolicies(policies);
                    if (store is not null)
                    {
                        services.AddSingleton<IOutputCacheStore>(store);
                    }
                });
                web.Configure(app =>
                {
                    app.UseRouting();
                    app.Use(async (context, next) =>
                    {
                        var name = context.Request.Headers.TryGetValue("X-User", out var user) ? user.ToString() : string.Empty;
                        if (name.Length > 0)
                        {
                            var claim = new Claim(ClaimTypes.NameIdentifier, name);
                            context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { claim }, "test"));
                        }

                        await next(context);
                    });
                    app.UseOutputCache();
                    app.UseEndpoints(routes => endpoints(routes, hits));
                });
            })
            .Build();
        await host.StartAsync();
        return new TestApp(host, Requests.ClientOf(host.Services), hits, store);
    }

    public static Action<HttpRequestMessage> Authorization()
    {
        return request => request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "test");
    }

    public static Action<HttpRequestMessage> User(string name, bool authorization)
    {
        return request =>
        {
            request.Headers.Add("X-User", name);
            if (authorization)
            {
                Authorization()(request);
            }
        };
    }

    public static Action<HttpRequestMessage> Header(string name, string value)
    {
        return request => request.Headers.Add(name, value);
    }

    public Task<Reply> SendAsync(HttpMethod method, string path, Action<HttpRequestMessage>? configure = null)
    {
        return Requests.SendAsync(Client, method, path, configure);
    }

    public Task<Reply> GetAsync(string path, Action<HttpRequestMessage>? configure = null)
    {
        return SendAsync(HttpMethod.Get, path, configure);
    }

    public ValueTask InvalidateAsync(string tag)
    {
        return Services.GetRequiredService<ICacheInvalidator>().InvalidateAsync(tag);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _host.StopAsync();
        _host.Dispose();
    }
}
