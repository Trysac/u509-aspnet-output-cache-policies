namespace Trysac.AspnetOutputCachePolicies;

/// <summary>Removes cached responses by tag.</summary>
public interface ICacheInvalidator
{
    /// <summary>Evicts every cached response stored under <paramref name="tag"/>.</summary>
    /// <param name="tag">The resolved tag, for example <c>product:7</c>.</param>
    /// <param name="cancellationToken">Cancels the eviction.</param>
    /// <returns>A task that completes when the tag was evicted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tag"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="tag"/> is blank or longer than <see cref="TagTemplate.MaxTagLength"/>.</exception>
    ValueTask InvalidateAsync(string tag, CancellationToken cancellationToken = default);
}
