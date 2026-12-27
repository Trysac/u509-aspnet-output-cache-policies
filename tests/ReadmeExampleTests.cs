using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Trysac.AspnetOutputCachePolicies.Tests;

/// <summary>Runs the README example as written (the web server is swapped for the test server).</summary>
public sealed class ReadmeExampleTests
{
    [Fact(DisplayName = "the README example runs as written")]
    public async Task ReadmeExampleRunsAsWritten()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddCachePolicies(b => b.Add("products", p => p.WithTags("product:{id}").VaryByQuery("page").ExpireAfter(TimeSpan.FromMinutes(5))));
        await using var app = builder.Build();
        app.UseOutputCache();
        app.MapGet("/products/{id}", (string id) => $"product {id}").CacheOutput("products");
        app.MapPut("/products/{id}", (string id) => Results.NoContent()).InvalidateOnSuccess("product:{id}");
        await Requests.StartAsync(app);
        using var client = Requests.ClientOf(app.Services);

        var read = await Requests.SendAsync(client, HttpMethod.Get, "/products/7");
        var write = await Requests.SendAsync(client, HttpMethod.Put, "/products/7");

        Assert.Equal(HttpStatusCode.OK, read.Status);
        Assert.Equal("product 7", read.Body);
        Assert.Equal(HttpStatusCode.NoContent, write.Status);
    }
}
