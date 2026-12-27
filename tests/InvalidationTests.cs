using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Trysac.AspnetOutputCachePolicies.Tests;

/// <summary>Tests of tag invalidation: the invalidator and the InvalidateOnSuccess convention.</summary>
public sealed class InvalidationTests
{
    private static Task<TestApp> StartAsync(string template, bool recordingStore = false) =>
        TestApp.StartAsync(
            b => b.Add("products", p => p.WithTags("product:{id}")),
            (routes, hits) =>
            {
                routes.MapGet("/products/{id}", (string id) =>
                {
                    hits.Hit($"get:{id}");
                    return $"product {id}";
                }).CacheOutput("products");
                routes.MapPut("/products/{id}", (string id, bool? conflict) =>
                {
                    hits.Hit($"put:{id}");
                    return conflict is true ? Results.Conflict() : Results.Ok();
                }).InvalidateOnSuccess(template);
            },
            recordingStore);

    [Fact(DisplayName = "InvalidateOnSuccess(\"product:{id}\") on a PUT endpoint removes the tag after a 2xx response and keeps it after a 409")]
    public async Task InvalidatesOnlyAfterSuccess()
    {
        await using var app = await StartAsync("product:{id}");
        await app.GetAsync("/products/7");
        Assert.Equal(1, app.Hits.Count("get:7"));

        var conflict = await app.SendAsync(HttpMethod.Put, "/products/7?conflict=true");
        Assert.Equal(System.Net.HttpStatusCode.Conflict, conflict.Status);
        await app.GetAsync("/products/7");
        Assert.Equal(1, app.Hits.Count("get:7"));

        var success = await app.SendAsync(HttpMethod.Put, "/products/7");
        Assert.Equal(System.Net.HttpStatusCode.OK, success.Status);
        await app.GetAsync("/products/7");
        Assert.Equal(2, app.Hits.Count("get:7"));
    }

    [Fact(DisplayName = "InvalidateOnSuccess with an unknown route value fails before the handler runs")]
    public async Task UnknownRouteValueFailsBeforeTheHandler()
    {
        await using var app = await StartAsync("product:{sku}");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => app.SendAsync(HttpMethod.Put, "/products/7"));

        Assert.Equal("route value 'sku' was not found", error.Message);
        Assert.Equal(0, app.Hits.Count("put:7"));
    }

    [Fact(DisplayName = "the invalidator evicts the tag in the store")]
    public async Task InvalidatorEvictsTheTag()
    {
        await using var app = await StartAsync("product:{id}", recordingStore: true);
        await app.GetAsync("/products/7");

        await app.InvalidateAsync("product:7");
        await app.GetAsync("/products/7");

        Assert.Contains("product:7", app.Store!.Evictions);
        Assert.Equal(2, app.Hits.Count("get:7"));
    }

    [Fact(DisplayName = "the invalidator rejects blank, null and overlong tags")]
    public async Task InvalidatorRejectsBadTags()
    {
        await using var app = await StartAsync("product:{id}");

        await Assert.ThrowsAsync<ArgumentException>(async () => await app.InvalidateAsync(string.Empty));
        await Assert.ThrowsAsync<ArgumentException>(async () => await app.InvalidateAsync("   "));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await app.InvalidateAsync(null!));
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await app.InvalidateAsync(new string('t', TagTemplate.MaxTagLength + 1)));
    }

    [Fact(DisplayName = "InvalidateOnSuccess validates its arguments")]
    public async Task InvalidateOnSuccessValidatesArguments()
    {
        await using var host = WebApplication.CreateBuilder().Build();
        var route = host.MapPut("/p/{id}", (string id) => "x");

        Assert.Throws<ArgumentNullException>(
            () => CacheInvalidationExtensions.InvalidateOnSuccess<RouteHandlerBuilder>(null!, "product:{id}"));
        Assert.Throws<ArgumentNullException>(() => route.InvalidateOnSuccess(null!));
        Assert.Throws<ArgumentException>(() => route.InvalidateOnSuccess());
        Assert.Throws<ArgumentException>(
            () => route.InvalidateOnSuccess(Enumerable.Repeat("t", CachePolicyOptions.MaxTags + 1).ToArray()));
        Assert.Throws<ArgumentException>(() => route.InvalidateOnSuccess("product:{"));
        Assert.Same(route, route.InvalidateOnSuccess("product:{id}"));
    }
}
