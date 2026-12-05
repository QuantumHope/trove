using Microsoft.Extensions.DependencyInjection;
using Trove.Core.Resume;
using Trove.UI.Resume;

namespace Trove.Tests;

/// <summary>Resume points in memory, newest-wins like the module.</summary>
internal sealed class FakeResumeStore : IResumeStore
{
    private readonly Dictionary<(ResumeKind, string), ResumePoint> points = [];

    public List<(ResumeKind Kind, string ItemId, SaveResumeRequest Request)> Saves { get; } = [];
    public List<(ResumeKind Kind, string ItemId)> Deletes { get; } = [];
    public string? SaveFailure { get; set; }

    public void Put(ResumePoint point) => points[(point.Kind, point.ItemId)] = point;

    public ResumePoint? Find(ResumeKind kind, string id) => points.GetValueOrDefault((kind, id));

    /// <summary>When set, reading the list waits on it, like a slow network.</summary>
    public TaskCompletionSource? ListGate { get; set; }

    /// <summary>How often one item's own route was read; it answers 404 for none, which isn't kept for offline.</summary>
    public int SingleReads { get; private set; }

    public async Task<ResumePoints> GetAllAsync(CancellationToken cancellationToken = default)
    {
        if (ListGate is { } gate)
        {
            await gate.Task;
        }

        return new ResumePoints([.. points.Values]);
    }

    public Task<ResumePoint?> GetAsync(ResumeKind kind, string itemId, CancellationToken cancellationToken = default)
    {
        SingleReads++;
        return Task.FromResult(Find(kind, itemId));
    }

    /// <summary>When set, a save waits on it before CORA takes it, like a request still on its way.</summary>
    public TaskCompletionSource? SaveGate { get; set; }

    /// <summary>When set, a save throws it, such as an answer that can't be read.</summary>
    public Exception? SaveError { get; set; }

    public async Task<SaveResumeResult> SaveAsync(ResumeKind kind, string itemId, SaveResumeRequest request, CancellationToken cancellationToken = default)
    {
        Saves.Add((kind, itemId, request));
        if (SaveFailure is not null)
        {
            throw new HttpRequestException(SaveFailure);
        }

        if (SaveError is not null)
        {
            throw SaveError;
        }

        if (SaveGate is { } gate)
        {
            await gate.Task;
        }

        if (Find(kind, itemId) is { } kept && kept.At > request.At)
        {
            return new SaveResumeResult(false, kept);
        }

        var point = new ResumePoint(kind, itemId, request.Unit, request.Value, request.At, request.Device);
        Put(point);
        return new SaveResumeResult(true, point);
    }

    public Task DeleteAsync(ResumeKind kind, string itemId, CancellationToken cancellationToken = default)
    {
        Deletes.Add((kind, itemId));
        points.Remove((kind, itemId));
        return Task.CompletedTask;
    }
}

internal static class ResumeServices
{
    /// <summary>Registers a store in memory and the pages' resume service over it.</summary>
    public static FakeResumeStore AddFakeResume(this IServiceCollection services)
    {
        var store = new FakeResumeStore();
        services.AddSingleton<IResumeStore>(store);
        services.AddScoped<ResumeSpots>();
        return store;
    }
}
