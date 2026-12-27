namespace Trysac.AspnetOutputCachePolicies;

/// <summary>
/// Fluent configuration of one named cache policy. Only GET and HEAD requests are cached; responses with
/// <c>Set-Cookie</c> or a status other than 200 are never stored; requests with an <c>Authorization</c> header or
/// an authenticated user are not cached unless <see cref="VaryByUser"/> is called.
/// </summary>
public sealed class CachePolicyOptions
{
    /// <summary>Maximum number of tag templates per policy.</summary>
    public const int MaxTags = 16;

    /// <summary>Maximum number of query, header or route value names per list.</summary>
    public const int MaxNames = 32;

    /// <summary>Maximum length of a policy, query, header or route value name.</summary>
    public const int MaxNameLength = 128;

    /// <summary>Longest allowed expiration.</summary>
    public static readonly TimeSpan MaxExpiration = TimeSpan.FromDays(365);

    private readonly List<TagTemplate> _tags = [];
    private readonly List<string> _queryKeys = [];
    private readonly List<string> _headerNames = [];
    private readonly List<string> _routeValueNames = [];
    private bool _varyByUser;
    private TimeSpan? _expiry;

    internal CachePolicyOptions()
    {
    }

    /// <summary>Tags every stored response with the given templates, for example <c>product:{id}</c>.</summary>
    /// <param name="templates">Tag templates; placeholders are filled from the route values of the request.</param>
    /// <returns>This instance.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">No template, too many templates or an invalid template.</exception>
    public CachePolicyOptions WithTags(params string[] templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        if (templates.Length == 0)
        {
            throw new ArgumentException("at least one tag template is required", nameof(templates));
        }

        foreach (var template in templates)
        {
            if (_tags.Count >= MaxTags)
            {
                throw new ArgumentException("too many tag templates", nameof(templates));
            }

            _tags.Add(TagTemplate.Parse(template));
        }

        return this;
    }

    /// <summary>Varies the cache entry only by the named query parameters; all other parameters are ignored.</summary>
    /// <param name="names">Query parameter names.</param>
    /// <returns>This instance.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">No name, a blank or too long name, or too many names.</exception>
    public CachePolicyOptions VaryByQuery(params string[] names)
    {
        AddNames(_queryKeys, names, nameof(names));
        return this;
    }

    /// <summary>Varies the cache entry by the named request headers.</summary>
    /// <param name="names">Header names.</param>
    /// <returns>This instance.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">No name, a blank or too long name, or too many names.</exception>
    public CachePolicyOptions VaryByHeader(params string[] names)
    {
        AddNames(_headerNames, names, nameof(names));
        return this;
    }

    /// <summary>Varies the cache entry by the named route values.</summary>
    /// <param name="names">Route value names.</param>
    /// <returns>This instance.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">No name, a blank or too long name, or too many names.</exception>
    public CachePolicyOptions VaryByRouteValue(params string[] names)
    {
        AddNames(_routeValueNames, names, nameof(names));
        return this;
    }

    /// <summary>Caches authenticated requests per user instead of refusing them. Authentication must run before the output cache.</summary>
    /// <returns>This instance.</returns>
    public CachePolicyOptions VaryByUser()
    {
        _varyByUser = true;
        return this;
    }

    /// <summary>Sets how long a stored response stays valid.</summary>
    /// <param name="duration">A duration greater than zero and at most <see cref="MaxExpiration"/>.</param>
    /// <returns>This instance.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is zero, negative or above <see cref="MaxExpiration"/>.</exception>
    public CachePolicyOptions ExpireAfter(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(duration, MaxExpiration);
        _expiry = duration;
        return this;
    }

    internal NamedCachePolicy Build()
    {
        return new NamedCachePolicy(
            _tags.ToArray(),
            _queryKeys.ToArray(),
            _headerNames.ToArray(),
            _routeValueNames.ToArray(),
            _varyByUser,
            _expiry);
    }

    private static void AddNames(List<string> target, string[] names, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(names, parameterName);
        if (names.Length == 0)
        {
            throw new ArgumentException("at least one name is required", parameterName);
        }

        foreach (var name in names)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name, parameterName);
            if (name.Length > MaxNameLength)
            {
                throw new ArgumentException("name is too long", parameterName);
            }

            if (target.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (target.Count >= MaxNames)
            {
                throw new ArgumentException("too many names", parameterName);
            }

            target.Add(name);
        }
    }
}
