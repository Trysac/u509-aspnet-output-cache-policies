using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Routing;

namespace Trysac.AspnetOutputCachePolicies;

/// <summary>
/// A cache tag template such as <c>product:{id}</c>. Each <c>{name}</c> placeholder is replaced by the route
/// value of that name when the tag is resolved for a request.
/// </summary>
public sealed class TagTemplate
{
    /// <summary>Maximum length of a template in characters.</summary>
    public const int MaxTemplateLength = 256;

    /// <summary>Maximum length of a placeholder name in characters.</summary>
    public const int MaxNameLength = 64;

    /// <summary>Maximum length of a resolved tag in characters; longer tags are never stored.</summary>
    public const int MaxTagLength = 512;

    private readonly Segment[] _segments;

    private TagTemplate(string template, Segment[] segments)
    {
        Template = template;
        _segments = segments;
    }

    /// <summary>Gets the original template text.</summary>
    public string Template { get; }

    /// <summary>Parses a template.</summary>
    /// <param name="template">Literal text with optional <c>{name}</c> placeholders.</param>
    /// <returns>The parsed template.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="template"/> is null.</exception>
    /// <exception cref="ArgumentException">The template is blank, too long, has unbalanced braces or an invalid placeholder name.</exception>
    public static TagTemplate Parse(string template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        if (template.Length > MaxTemplateLength)
        {
            throw new ArgumentException("tag template is too long", nameof(template));
        }

        var segments = new List<Segment>();
        var literal = new StringBuilder();
        var index = 0;
        while (index < template.Length)
        {
            var current = template[index];
            if (current == '}')
            {
                throw new ArgumentException("tag template has an unmatched closing brace", nameof(template));
            }

            if (current != '{')
            {
                literal.Append(current);
                index++;
                continue;
            }

            var close = template.IndexOf('}', index + 1);
            if (close < 0)
            {
                throw new ArgumentException("tag template has an unclosed brace", nameof(template));
            }

            var name = template[(index + 1)..close];
            if (!IsValidName(name))
            {
                throw new ArgumentException("tag template has an invalid route value name", nameof(template));
            }

            if (literal.Length > 0)
            {
                segments.Add(new Segment(literal.ToString(), false));
                literal.Clear();
            }

            segments.Add(new Segment(name, true));
            index = close + 1;
        }

        if (literal.Length > 0)
        {
            segments.Add(new Segment(literal.ToString(), false));
        }

        return new TagTemplate(template, segments.ToArray());
    }

    /// <summary>Tells whether a resolved tag can be stored: not blank and at most <see cref="MaxTagLength"/> characters.</summary>
    /// <param name="tag">The resolved tag.</param>
    /// <returns>True when the tag is storable.</returns>
    public static bool IsValidTag(string? tag)
    {
        return !string.IsNullOrWhiteSpace(tag) && tag.Length <= MaxTagLength;
    }

    /// <summary>Replaces every placeholder with the route value of the same name.</summary>
    /// <param name="routeValues">The route values of the current request.</param>
    /// <returns>The resolved tag.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="routeValues"/> is null.</exception>
    /// <exception cref="InvalidOperationException">A placeholder has no route value (missing, null or empty).</exception>
    public string Resolve(RouteValueDictionary routeValues)
    {
        ArgumentNullException.ThrowIfNull(routeValues);
        var builder = new StringBuilder(Template.Length);
        foreach (var segment in _segments)
        {
            if (!segment.IsRouteValue)
            {
                builder.Append(segment.Value);
                continue;
            }

            if (!routeValues.TryGetValue(segment.Value, out var raw) || raw is null)
            {
                throw new InvalidOperationException($"route value '{segment.Value}' was not found");
            }

            var text = Convert.ToString(raw, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(text))
            {
                throw new InvalidOperationException($"route value '{segment.Value}' was not found");
            }

            builder.Append(text);
        }

        return builder.ToString();
    }

    /// <summary>Returns the template text.</summary>
    /// <returns>The template text.</returns>
    public override string ToString()
    {
        return Template;
    }

    private static bool IsValidName(string name)
    {
        return name.Length is > 0 and <= MaxNameLength && name.All(IsNameChar);
    }

    private static bool IsNameChar(char value)
    {
        return char.IsAsciiLetterOrDigit(value) || value is '_' or '-' or '.';
    }

    private sealed record Segment(string Value, bool IsRouteValue);
}
