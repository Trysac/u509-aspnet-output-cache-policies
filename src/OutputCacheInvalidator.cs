using Microsoft.AspNetCore.OutputCaching;

namespace Trysac.AspnetOutputCachePolicies;

internal sealed class OutputCacheInvalidator : ICacheInvalidator
{
    private readonly IOutputCacheStore _store;

    public OutputCacheInvalidator(IOutputCacheStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public ValueTask InvalidateAsync(string tag, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        if (tag.Length > TagTemplate.MaxTagLength)
        {
            throw new ArgumentException("tag is too long", nameof(tag));
        }

        return _store.EvictByTagAsync(tag, cancellationToken);
    }
}
