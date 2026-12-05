namespace Trove.Core.Resume;

/// <summary>Resume points, kept by CORA's Trove module for the signed-in account.</summary>
public interface IResumeStore
{
    Task<ResumePoints> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>The point for one item, or null when there's none.</summary>
    Task<ResumePoint?> GetAsync(ResumeKind kind, string itemId, CancellationToken cancellationToken = default);

    /// <summary>Saves a point. An older one than CORA has isn't kept; the answer carries the one that is.</summary>
    /// <exception cref="KeyNotFoundException">The item isn't in Trove.</exception>
    /// <exception cref="ArgumentException">The value is out of range; the message says why.</exception>
    Task<SaveResumeResult> SaveAsync(ResumeKind kind, string itemId, SaveResumeRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(ResumeKind kind, string itemId, CancellationToken cancellationToken = default);
}
