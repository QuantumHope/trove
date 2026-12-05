using System.Text.Json.Serialization;

namespace Trove.Core.Resume;

/// <summary>
/// What a resume point is for. The wire shapes in this file match CORA's Trove module (<c>CORA.Trove.Resume</c>) field
/// for field (ADR-126).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ResumeKind>))]
public enum ResumeKind
{
    Playthrough,
    Article,
    Book,
}

/// <summary>
/// What a point's value counts. A playthrough counts seconds; an article, percent read; a book, a page, a percent, or
/// seconds into the audiobook.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ResumeUnit>))]
public enum ResumeUnit
{
    Seconds,
    Percent,
    Page,
}

/// <summary>Where you stopped in one thing, kept in CORA so every device picks up from it.</summary>
/// <param name="ItemId">The playthrough's video id, the article's id or the book's id.</param>
/// <param name="Value">Seconds, percent or page, with up to two decimals.</param>
/// <param name="At">When the spot was taken. The newest wins.</param>
/// <param name="Device">A short label for where it was taken: "phone", "desktop window" or "browser".</param>
public sealed record ResumePoint(ResumeKind Kind, string ItemId, ResumeUnit Unit, decimal Value, DateTimeOffset At, string? Device);

public sealed record ResumePoints(IReadOnlyList<ResumePoint> Points);

public sealed record SaveResumeRequest(ResumeUnit Unit, decimal Value, DateTimeOffset At, string? Device);

/// <param name="Kept">False when a newer point was there already; <paramref name="Point"/> is the one CORA kept.</param>
public sealed record SaveResumeResult(bool Kept, ResumePoint Point);
