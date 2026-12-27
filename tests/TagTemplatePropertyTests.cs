using System.Globalization;
using FsCheck.Xunit;
using Microsoft.AspNetCore.Routing;

namespace Trysac.AspnetOutputCachePolicies.Tests;

/// <summary>Property tests of tag template resolution against plain string concatenation.</summary>
public sealed class TagTemplatePropertyTests
{
    private static readonly TagTemplate Template = TagTemplate.Parse("item:{id}:v{version}");

    [Property]
    public bool ResolveMatchesStringConcatenation(int id, int version)
    {
        var routes = new RouteValueDictionary { ["id"] = id, ["version"] = version };
        var expected = "item:" + id.ToString(CultureInfo.InvariantCulture)
            + ":v" + version.ToString(CultureInfo.InvariantCulture);

        return Template.Resolve(routes) == expected;
    }

    [Property]
    public bool LiteralOnlyTemplatesResolveToThemselves(int number)
    {
        var text = "tag-" + number.ToString(CultureInfo.InvariantCulture);

        return TagTemplate.Parse(text).Resolve(new RouteValueDictionary()) == text;
    }
}
