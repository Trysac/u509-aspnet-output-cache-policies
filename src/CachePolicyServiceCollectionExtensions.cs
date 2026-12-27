using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Trysac.AspnetOutputCachePolicies;

/// <summary>Registration of named cache policies.</summary>
public static class CachePolicyServiceCollectionExtensions
{
    /// <summary>
    /// Registers the named policies in the ASP.NET Core output cache and an <see cref="ICacheInvalidator"/>.
    /// Call <c>UseOutputCache()</c> after routing (and after authentication when using <c>VaryByUser</c>).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Adds the named policies.</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static IServiceCollection AddCachePolicies(this IServiceCollection services, Action<CachePolicyBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new CachePolicyBuilder();
        configure(builder);
        var policies = builder.Build();

        services.AddOutputCache(options =>
        {
            foreach (var (name, policy) in policies)
            {
                options.AddPolicy(name, policy);
            }
        });
        services.TryAddSingleton<ICacheInvalidator>(
            provider => new OutputCacheInvalidator(provider.GetRequiredService<IOutputCacheStore>()));
        return services;
    }
}
