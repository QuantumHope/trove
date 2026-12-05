using System.Diagnostics.CodeAnalysis;
using Trove.Core.Resume;

namespace Trove.UI.Resume;

/// <summary>
/// A page's resume points by item, read from CORA after the page shows. A move, an edit or an Undo can change a spot
/// while that read is on its way, so the read fills in only the items nothing changed since it started.
/// </summary>
public sealed class SpotTable<TKey> where TKey : notnull
{
    private readonly Dictionary<TKey, ResumePoint> points = [];
    private readonly Dictionary<TKey, long> changedAt = [];
    private long clock;

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out ResumePoint point) => points.TryGetValue(key, out point);

    public ResumePoint? GetValueOrDefault(TKey key) => points.GetValueOrDefault(key);

    public ResumePoint this[TKey key]
    {
        set
        {
            points[key] = value;
            Touch(key);
        }
    }

    public bool Remove(TKey key)
    {
        Touch(key);
        return points.Remove(key);
    }

    public bool Remove(TKey key, [MaybeNullWhen(false)] out ResumePoint point)
    {
        Touch(key);
        return points.Remove(key, out point);
    }

    /// <summary>Marks the start of a read, for <see cref="Apply"/>.</summary>
    public long StartRead() => ++clock;

    /// <summary>
    /// Takes what a read started at <paramref name="started"/> found: each item becomes what CORA had, unless the page
    /// changed it after the read started.
    /// </summary>
    public void Apply(long started, IReadOnlyDictionary<TKey, ResumePoint> read)
    {
        foreach (var key in points.Keys.Union(read.Keys).ToList())
        {
            if (changedAt.TryGetValue(key, out var at) && at > started)
            {
                continue;
            }

            if (read.TryGetValue(key, out var point))
            {
                points[key] = point;
            }
            else
            {
                points.Remove(key);
            }
        }
    }

    private void Touch(TKey key) => changedAt[key] = ++clock;
}
