using Microsoft.AspNetCore.Routing;
using Xunit;

namespace Trysac.AspnetOutputCachePolicies.Tests;

/// <summary>Tests of tag template parsing and resolution.</summary>
public sealed class TagTemplateTests
{
    [Fact]
    public void ResolvesPlaceholdersFromRouteValues()
    {
        var template = TagTemplate.Parse("product:{id}");
        var routes = new RouteValueDictionary { ["id"] = 7 };

        Assert.Equal("product:7", template.Resolve(routes));
        Assert.Equal("product:{id}", template.Template);
        Assert.Equal("product:{id}", template.ToString());
    }

    [Fact]
    public void ResolvesSeveralPlaceholdersAndLiteralOnlyTemplates()
    {
        var routes = new RouteValueDictionary { ["shop"] = "north", ["id"] = "7" };

        Assert.Equal("shop:north:item-7", TagTemplate.Parse("shop:{shop}:item-{id}").Resolve(routes));
        Assert.Equal("all-products", TagTemplate.Parse("all-products").Resolve(routes));
    }

    [Fact]
    public void MissingNullAndEmptyRouteValuesThrow()
    {
        var template = TagTemplate.Parse("product:{sku}");

        var missing = Assert.Throws<InvalidOperationException>(() => template.Resolve(new RouteValueDictionary()));
        var nullValue = Assert.Throws<InvalidOperationException>(
            () => template.Resolve(new RouteValueDictionary { ["sku"] = null }));
        var empty = Assert.Throws<InvalidOperationException>(
            () => template.Resolve(new RouteValueDictionary { ["sku"] = string.Empty }));

        Assert.Equal("route value 'sku' was not found", missing.Message);
        Assert.Equal("route value 'sku' was not found", nullValue.Message);
        Assert.Equal("route value 'sku' was not found", empty.Message);
    }

    [Fact]
    public void ResolveRejectsNullRouteValues()
    {
        Assert.Throws<ArgumentNullException>(() => TagTemplate.Parse("a:{id}").Resolve(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("product:{")]
    [InlineData("product:}")]
    [InlineData("{}")]
    [InlineData("{a b}")]
    [InlineData("{{id}}")]
    [InlineData("a{b}c}")]
    public void InvalidTemplatesAreRejected(string template)
    {
        Assert.Throws<ArgumentException>(() => TagTemplate.Parse(template));
    }

    [Fact]
    public void NullOverlongAndOverlongNameTemplatesAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => TagTemplate.Parse(null!));
        Assert.Throws<ArgumentException>(() => TagTemplate.Parse(new string('a', TagTemplate.MaxTemplateLength + 1)));
        Assert.Throws<ArgumentException>(
            () => TagTemplate.Parse("{" + new string('a', TagTemplate.MaxNameLength + 1) + "}"));
    }

    [Fact]
    public void TheErrorMessageNeverEchoesTheTemplate()
    {
        var error = Assert.Throws<ArgumentException>(() => TagTemplate.Parse("secret-value:{"));

        Assert.DoesNotContain("secret-value", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("product:7", true)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData(null, false)]
    public void IsValidTagChecksBlankTags(string? tag, bool expected)
    {
        Assert.Equal(expected, TagTemplate.IsValidTag(tag));
    }

    [Fact]
    public void IsValidTagEnforcesTheLengthLimit()
    {
        Assert.True(TagTemplate.IsValidTag(new string('a', TagTemplate.MaxTagLength)));
        Assert.False(TagTemplate.IsValidTag(new string('a', TagTemplate.MaxTagLength + 1)));
    }
}
