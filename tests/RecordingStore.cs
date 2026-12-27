using Microsoft.AspNetCore.OutputCaching;

namespace Trysac.AspnetOutputCachePolicies.Tests;

internal sealed record StoredEntry(string Key, IReadOnlyList<string> Tags, TimeSpan ValidFor);

/// <summary>An in-memory output cache store that records what the middleware stores and evicts.</summary>
internal sealed class RecordingStore : IOutputCacheStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, byte[]> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _tagIndex = new(StringComparer.Ordinal);
    private readonly List<StoredEntry> _entries = [];
    private readonly List<string> _evictions = [];

    public IReadOnlyList<StoredEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    public IReadOnlyList<string> Evictions
    {
        get
        {
            lock (_gate)
            {
                return _evictions.ToArray();
            }
        }
    }

    public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _evictions.Add(tag);
            if (_tagIndex.Remove(tag, out var keys))
            {
                foreach (var key in keys)
                {
                    _values.Remove(key);
                }
            }
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return ValueTask.FromResult<byte[]?>(_values.TryGetValue(key, out var value) ? value : null);
        }
    }

    public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken)
    {
        var tagList = tags ?? [];
        lock (_gate)
        {
            _values[key] = value;
            _entries.Add(new StoredEntry(key, tagList, validFor));
            foreach (var tag in tagList)
            {
                if (!_tagIndex.TryGetValue(tag, out var keys))
                {
                    keys = new HashSet<string>(StringComparer.Ordinal);
                    _tagIndex[tag] = keys;
                }

                keys.Add(key);
            }
        }

        return ValueTask.CompletedTask;
    }
}
