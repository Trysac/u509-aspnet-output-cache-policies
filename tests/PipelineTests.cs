using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Trysac.AspnetOutputCachePolicies.Tests;

/// <summary>End-to-end tests that run a real pipeline on the test host.</summary>
public sealed class PipelineTests
{
    private const string QueryA = "?page=1&utm=a";
    private const string QueryB = "?page=1&utm=b";

    private static Task<TestApp> ProductsAsync(Action<CachePolicyOptions> policy, bool recordingStore = false) =>
        TestApp.StartAsync(
            b => b.Add("products", policy),
            (routes, hits) => routes.MapGet("/products/{id}", (string id) =>
            {
                hits.Hit($"get:{id}");
                return $"product {id}";
            }).CacheOutput("products"),
            recordingStore);

    private static Task<TestApp> MeAsync(Action<CachePolicyOptions> policy) =>
        TestApp.StartAsync(
            b => b.Add("per-user", policy),
            (routes, hits) => routes.MapGet("/me", (HttpContext context) =>
            {
                hits.Hit("me");
                return "hello " + context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            }).CacheOutput("per-user"));

    private static Task<TestApp> ItemsAsync(Action<CachePolicyOptions> policy) =>
        TestApp.StartAsync(
            b => b.Add("items", policy),
            (routes, hits) => routes.MapGet("/items", () =>
            {
                hits.Hit("items");
                return "items";
            }).CacheOutput("items"));

    [Fact(DisplayName = "two equal requests run the handler once")]
    public async Task TwoEqualRequestsRunTheHandlerOnce()
    {
        await using var app = await ProductsAsync(p => p.ExpireAfter(TimeSpan.FromMinutes(1)));

        var first = await app.GetAsync("/products/7");
        var second = await app.GetAsync("/products/7");

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal("product 7", second.Body);
        Assert.Equal(1, app.Hits.Count("get:7"));
    }

    [Fact(DisplayName = "WithTags(\"product:{id}\") stores the tag product:7 for /products/7")]
    public async Task WithTagsFillsTheTagFromTheRoute()
    {
        await using var app = await ProductsAsync(p => p.WithTags("product:{id}"), recordingStore: true);

        await app.GetAsync("/products/7");

        var entry = Assert.Single(app.Store!.Entries);
        Assert.Contains("product:7", entry.Tags);
    }

    [Fact(DisplayName = "InvalidateAsync(\"product:7\") reruns /products/7 while /products/8 stays cached")]
    public async Task InvalidatingATagReRunsOnlyThatProduct()
    {
        await using var app = await ProductsAsync(p => p.WithTags("product:{id}"));
        await app.GetAsync("/products/7");
        await app.GetAsync("/products/8");

        await app.InvalidateAsync("product:7");
        await app.GetAsync("/products/7");
        await app.GetAsync("/products/8");

        Assert.Equal(2, app.Hits.Count("get:7"));
        Assert.Equal(1, app.Hits.Count("get:8"));
    }

    [Fact(DisplayName = "a template with an unknown route value throws InvalidOperationException")]
    public async Task UnknownRouteValueThrows()
    {
        await using var app = await ProductsAsync(p => p.WithTags("product:{sku}"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => app.GetAsync("/products/7"));

        Assert.Equal("route value 'sku' was not found", error.Message);
        Assert.Equal(0, app.Hits.Count("get:7"));
    }

    [Fact(DisplayName = "by default a request with an Authorization header is not cached")]
    public async Task AuthorizationHeaderIsNotCachedByDefault()
    {
        await using var app = await ProductsAsync(_ => { });

        await app.GetAsync("/products/7", TestApp.Authorization());
        await app.GetAsync("/products/7", TestApp.Authorization());
        await app.GetAsync("/products/8");
        await app.GetAsync("/products/8");

        Assert.Equal(2, app.Hits.Count("get:7"));
        Assert.Equal(1, app.Hits.Count("get:8"));
    }

    [Fact(DisplayName = "by default an authenticated user without an Authorization header is not cached")]
    public async Task AuthenticatedUserIsNotCachedByDefault()
    {
        await using var app = await ProductsAsync(_ => { });

        await app.GetAsync("/products/9", TestApp.User("ana", authorization: false));
        await app.GetAsync("/products/9", TestApp.User("ana", authorization: false));

        Assert.Equal(2, app.Hits.Count("get:9"));
    }

    [Fact(DisplayName = "VaryByUser() caches per user and user ana never receives the response of user luis")]
    public async Task VaryByUserSeparatesUsers()
    {
        await using var app = await MeAsync(p => p.VaryByUser());

        var ana1 = await app.GetAsync("/me", TestApp.User("ana", authorization: true));
        var ana2 = await app.GetAsync("/me", TestApp.User("ana", authorization: true));
        var luis = await app.GetAsync("/me", TestApp.User("luis", authorization: true));
        var ana3 = await app.GetAsync("/me", TestApp.User("ana", authorization: true));

        Assert.Equal("hello ana", ana1.Body);
        Assert.Equal("hello ana", ana2.Body);
        Assert.Equal("hello luis", luis.Body);
        Assert.Equal("hello ana", ana3.Body);
        Assert.Equal(2, app.Hits.Count("me"));
    }

    [Fact(DisplayName = "VaryByUser() does not cache an Authorization header that identifies nobody")]
    public async Task VaryByUserRefusesUnidentifiedCredentials()
    {
        await using var app = await MeAsync(p => p.VaryByUser());

        await app.GetAsync("/me", TestApp.Authorization());
        await app.GetAsync("/me", TestApp.Authorization());

        Assert.Equal(2, app.Hits.Count("me"));
    }

    [Fact(DisplayName = "VaryByUser() shares one entry between anonymous requests")]
    public async Task VaryByUserCachesAnonymousRequests()
    {
        await using var app = await MeAsync(p => p.VaryByUser());

        await app.GetAsync("/me");
        await app.GetAsync("/me");

        Assert.Equal(1, app.Hits.Count("me"));
    }

    [Fact(DisplayName = "VaryByQuery(\"page\") ignores the other parameters")]
    public async Task VaryByQueryIgnoresOtherParameters()
    {
        await using var app = await ItemsAsync(p => p.VaryByQuery("page"));

        await app.GetAsync("/items" + QueryA);
        await app.GetAsync("/items" + QueryB);
        Assert.Equal(1, app.Hits.Count("items"));

        await app.GetAsync("/items?page=2");
        Assert.Equal(2, app.Hits.Count("items"));
    }

    [Fact(DisplayName = "without VaryByQuery every query parameter varies the entry")]
    public async Task DefaultVariesByEveryQueryParameter()
    {
        await using var app = await ItemsAsync(_ => { });

        await app.GetAsync("/items" + QueryA);
        await app.GetAsync("/items" + QueryB);

        Assert.Equal(2, app.Hits.Count("items"));
    }

    [Fact(DisplayName = "VaryByHeader varies the entry by the header value")]
    public async Task VaryByHeaderSeparatesValues()
    {
        await using var app = await TestApp.StartAsync(
            b => b.Add("tenants", p => p.VaryByHeader("X-Tenant")),
            (routes, hits) => routes.MapGet("/tenant", (HttpContext context) =>
            {
                hits.Hit("tenant");
                return "tenant " + context.Request.Headers.TryGetValue("X-Tenant", out var value);
            }).CacheOutput("tenants"));

        await app.GetAsync("/tenant", TestApp.Header("X-Tenant", "a"));
        await app.GetAsync("/tenant", TestApp.Header("X-Tenant", "a"));
        Assert.Equal(1, app.Hits.Count("tenant"));

        await app.GetAsync("/tenant", TestApp.Header("X-Tenant", "b"));
        Assert.Equal(2, app.Hits.Count("tenant"));
    }

    [Fact(DisplayName = "VaryByRouteValue varies the entry by the route value")]
    public async Task VaryByRouteValueSeparatesValues()
    {
        await using var app = await TestApp.StartAsync(
            b => b.Add("tenants", p => p.VaryByRouteValue("tenant")),
            (routes, hits) => routes.MapGet("/{tenant}/items", (string tenant) =>
            {
                hits.Hit($"tenant:{tenant}");
                return tenant;
            }).CacheOutput("tenants"));

        await app.GetAsync("/a/items");
        await app.GetAsync("/a/items");
        await app.GetAsync("/b/items");

        Assert.Equal(1, app.Hits.Count("tenant:a"));
        Assert.Equal(1, app.Hits.Count("tenant:b"));
    }

    [Fact(DisplayName = "a response with Set-Cookie or with a status other than 200 is never stored")]
    public async Task CookiesAndNon200AreNeverStored()
    {
        await using var app = await TestApp.StartAsync(
            b => b.Add("products", _ => { }),
            (routes, hits) =>
            {
                routes.MapGet("/ok", () =>
                {
                    hits.Hit("ok");
                    return "ok";
                }).CacheOutput("products");
                routes.MapGet("/cookie", (HttpContext context) =>
                {
                    hits.Hit("cookie");
                    context.Response.Headers.SetCookie = "session=1";
                    return "cookie";
                }).CacheOutput("products");
                routes.MapGet("/missing", () =>
                {
                    hits.Hit("missing");
                    return Results.NotFound();
                }).CacheOutput("products");
                routes.MapGet("/created", () =>
                {
                    hits.Hit("created");
                    return Results.Created("/created/1", "made");
                }).CacheOutput("products");
            });

        foreach (var path in new[] { "/ok", "/cookie", "/missing", "/created" })
        {
            await app.GetAsync(path);
            await app.GetAsync(path);
        }

        Assert.Equal(1, app.Hits.Count("ok"));
        Assert.Equal(2, app.Hits.Count("cookie"));
        Assert.Equal(2, app.Hits.Count("missing"));
        Assert.Equal(2, app.Hits.Count("created"));
    }

    [Theory(DisplayName = "only GET and HEAD are cached; a POST always runs the handler")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    public async Task UnsafeMethodsAlwaysRunTheHandler(string method)
    {
        await using var app = await TestApp.StartAsync(
            b => b.Add("products", _ => { }),
            (routes, hits) => routes.MapMethods("/products/{id}", [method], (string id) =>
            {
                hits.Hit("method");
                return "done";
            }).CacheOutput("products"));

        await app.SendAsync(new HttpMethod(method), "/products/7");
        await app.SendAsync(new HttpMethod(method), "/products/7");

        Assert.Equal(2, app.Hits.Count("method"));
    }

    [Fact(DisplayName = "HEAD requests are served by the cache pipeline")]
    public async Task HeadRequestsAreServed()
    {
        await using var app = await TestApp.StartAsync(
            b => b.Add("products", _ => { }),
            (routes, hits) => routes.MapMethods("/products/{id}", ["GET", "HEAD"], (string id) =>
            {
                hits.Hit("head");
                return "head";
            }).CacheOutput("products"));

        var first = await app.SendAsync(HttpMethod.Head, "/products/7");
        var second = await app.SendAsync(HttpMethod.Head, "/products/7");

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.InRange(app.Hits.Count("head"), 1, 2);
    }

    [Fact(DisplayName = "ExpireAfter sets the validity of the stored entry")]
    public async Task ExpireAfterSetsTheEntryLifetime()
    {
        await using var app = await ProductsAsync(p => p.ExpireAfter(TimeSpan.FromSeconds(30)), recordingStore: true);

        await app.GetAsync("/products/7");

        var entry = Assert.Single(app.Store!.Entries);
        Assert.Equal(TimeSpan.FromSeconds(30), entry.ValidFor);
    }

    [Fact(DisplayName = "a resolved tag longer than the limit is never stored")]
    public async Task OverlongTagsDisableCaching()
    {
        await using var app = await ProductsAsync(p => p.WithTags("product:{id}"));
        var id = new string('a', TagTemplate.MaxTagLength + 1);

        await app.GetAsync("/products/" + id);
        await app.GetAsync("/products/" + id);

        Assert.Equal(2, app.Hits.Count("get:" + id));
    }
}
