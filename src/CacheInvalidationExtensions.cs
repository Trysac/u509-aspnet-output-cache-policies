using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Trysac.AspnetOutputCachePolicies;

/// <summary>Tag invalidation for minimal API endpoints.</summary>
public static class CacheInvalidationExtensions
{
    /// <summary>
    /// Removes the resolved tags from the cache after the endpoint answers with a 2xx status; any other status keeps
    /// them. The eviction runs after the handler returns, before the result is written. A template with an unknown route value throws InvalidOperationException on every request. Works on minimal API endpoints.
    /// </summary>
    /// <typeparam name="TBuilder">The endpoint convention builder type.</typeparam>
    /// <param name="builder">The endpoint builder.</param>
    /// <param name="tagTemplates">Tag templates such as <c>product:{id}</c>, filled from the route values.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">No template, too many templates or an invalid template.</exception>
    public static TBuilder InvalidateOnSuccess<TBuilder>(this TBuilder builder, params string[] tagTemplates)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(tagTemplates);
        if (tagTemplates.Length == 0)
        {
            throw new ArgumentException("at least one tag template is required", nameof(tagTemplates));
        }

        if (tagTemplates.Length > CachePolicyOptions.MaxTags)
        {
            throw new ArgumentException("too many tag templates", nameof(tagTemplates));
        }

        var templates = tagTemplates.Select(TagTemplate.Parse).ToArray();
        builder.AddEndpointFilter((invocation, next) => InvokeAsync(invocation, next, templates));
        return builder;
    }

    private static async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext invocation,
        EndpointFilterDelegate next,
        TagTemplate[] templates)
    {
        var http = invocation.HttpContext;
        var invalidator = http.RequestServices.GetRequiredService<ICacheInvalidator>();
        var tags = new List<string>(templates.Length);
        foreach (var template in templates)
        {
            var tag = template.Resolve(http.Request.RouteValues);
            if (TagTemplate.IsValidTag(tag))
            {
                tags.Add(tag);
            }
        }

        var result = await next(invocation);
        var status = result is IStatusCodeHttpResult { StatusCode: { } code } ? code : http.Response.StatusCode;
        if (status is >= 200 and < 300)
        {
            foreach (var tag in tags)
            {
                await invalidator.InvalidateAsync(tag, CancellationToken.None);
            }
        }

        return result;
    }
}
