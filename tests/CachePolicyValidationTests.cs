using System.Globalization;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Trysac.AspnetOutputCachePolicies.Tests;

/// <summary>Tests of the configuration API and its limits.</summary>
public sealed class CachePolicyValidationTests
{
    private static void Register(Action<CachePolicyBuilder> configure) => new ServiceCollection().AddCachePolicies(configure);

    private static void Configure(Action<CachePolicyOptions> configure) => Register(b => b.Add("policy", configure));

    [Fact(DisplayName = "ExpireAfter(TimeSpan.Zero) throws ArgumentOutOfRangeException")]
    public void ExpireAfterZeroThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Configure(p => p.ExpireAfter(TimeSpan.Zero)));
    }

    [Fact]
    public void ExpireAfterRejectsNegativeAndTooLongDurations()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Configure(p => p.ExpireAfter(TimeSpan.FromSeconds(-1))));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Configure(p => p.ExpireAfter(CachePolicyOptions.MaxExpiration + TimeSpan.FromTicks(1))));
        Configure(p => p.ExpireAfter(CachePolicyOptions.MaxExpiration));
    }

    [Fact]
    public void FluentCallsReturnTheSameInstances()
    {
        Register(b =>
        {
            Assert.Same(b, b.Add("first", p =>
            {
                Assert.Same(p, p.WithTags("a:{id}").VaryByQuery("q").VaryByHeader("h").VaryByRouteValue("r")
                    .VaryByUser().ExpireAfter(TimeSpan.FromSeconds(5)));
            }));
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankPolicyNamesAreRejected(string name)
    {
        Assert.Throws<ArgumentException>(() => Register(b => b.Add(name, _ => { })));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => Register(b => b.Add(null!, _ => { })));
        Assert.Throws<ArgumentNullException>(() => Register(b => b.Add("a", null!)));
        Assert.Throws<ArgumentNullException>(
            () => CachePolicyServiceCollectionExtensions.AddCachePolicies(null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddCachePolicies(null!));
    }

    [Fact]
    public void DuplicateAndOverlongPolicyNamesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Register(b => b.Add("a", _ => { }).Add("A", _ => { })));
        Assert.Throws<ArgumentException>(
            () => Register(b => b.Add(new string('n', CachePolicyOptions.MaxNameLength + 1), _ => { })));
    }

    [Fact]
    public void TooManyPoliciesAreRejected()
    {
        Assert.Throws<InvalidOperationException>(() => Register(b =>
        {
            for (var i = 0; i <= CachePolicyBuilder.MaxPolicies; i++)
            {
                b.Add("p" + i.ToString(CultureInfo.InvariantCulture), _ => { });
            }
        }));
    }

    [Fact]
    public void WithTagsValidatesItsArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Configure(p => p.WithTags(null!)));
        Assert.Throws<ArgumentNullException>(() => Configure(p => p.WithTags((string)null!)));
        Assert.Throws<ArgumentException>(() => Configure(p => p.WithTags()));
        Assert.Throws<ArgumentException>(() => Configure(p => p.WithTags("product:{")));
        Assert.Throws<ArgumentException>(
            () => Configure(p => p.WithTags(Enumerable.Repeat("t", CachePolicyOptions.MaxTags + 1).ToArray())));
    }

    [Fact]
    public void NameListsValidateTheirArguments()
    {
        var tooMany = Enumerable.Range(0, CachePolicyOptions.MaxNames + 1)
            .Select(i => "n" + i.ToString(CultureInfo.InvariantCulture))
            .ToArray();
        var tooLong = new string('n', CachePolicyOptions.MaxNameLength + 1);

        Assert.Throws<ArgumentNullException>(() => Configure(p => p.VaryByQuery(null!)));
        Assert.Throws<ArgumentException>(() => Configure(p => p.VaryByQuery()));
        Assert.Throws<ArgumentException>(() => Configure(p => p.VaryByHeader(" ")));
        Assert.Throws<ArgumentException>(() => Configure(p => p.VaryByRouteValue(tooLong)));
        Assert.Throws<ArgumentException>(() => Configure(p => p.VaryByQuery(tooMany)));
        Configure(p => p.VaryByQuery("page", "PAGE", "page"));
    }

    [Fact]
    public void AddCachePoliciesRegistersTheInvalidatorAndTheNamedPolicies()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCachePolicies(b => b.Add("products", p => p.WithTags("product:{id}")));
        using var provider = services.BuildServiceProvider();

        var invalidator = provider.GetRequiredService<ICacheInvalidator>();
        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<OutputCacheOptions>>();

        Assert.NotNull(invalidator);
        Assert.NotNull(options.Value);
    }
}
