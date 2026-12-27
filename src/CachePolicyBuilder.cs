using Microsoft.AspNetCore.OutputCaching;

namespace Trysac.AspnetOutputCachePolicies;

/// <summary>Collects named cache policies for <see cref="CachePolicyServiceCollectionExtensions.AddCachePolicies"/>.</summary>
public sealed class CachePolicyBuilder
{
    /// <summary>Maximum number of policies one builder accepts.</summary>
    public const int MaxPolicies = 256;

    private readonly Dictionary<string, IOutputCachePolicy> _policies = new(StringComparer.OrdinalIgnoreCase);

    internal CachePolicyBuilder()
    {
    }

    /// <summary>Adds a named policy that <c>CacheOutput(name)</c> can use.</summary>
    /// <param name="name">The policy name.</param>
    /// <param name="configure">Configures the policy.</param>
    /// <returns>This instance.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The name is blank, too long or already used.</exception>
    /// <exception cref="InvalidOperationException">More than <see cref="MaxPolicies"/> policies.</exception>
    public CachePolicyBuilder Add(string name, Action<CachePolicyOptions> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);
        if (name.Length > CachePolicyOptions.MaxNameLength)
        {
            throw new ArgumentException("policy name is too long", nameof(name));
        }

        if (_policies.ContainsKey(name))
        {
            throw new ArgumentException("a policy with this name already exists", nameof(name));
        }

        if (_policies.Count >= MaxPolicies)
        {
            throw new InvalidOperationException("too many cache policies");
        }

        var options = new CachePolicyOptions();
        configure(options);
        _policies.Add(name, options.Build());
        return this;
    }

    internal IReadOnlyDictionary<string, IOutputCachePolicy> Build()
    {
        return new Dictionary<string, IOutputCachePolicy>(_policies, StringComparer.OrdinalIgnoreCase);
    }
}
