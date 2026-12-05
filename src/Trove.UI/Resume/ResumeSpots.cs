using Microsoft.JSInterop;
using Trove.Core.Resume;

namespace Trove.UI.Resume;

/// <summary>
/// The pages' way to resume points: CORA's store, with this device's label and the clock filled in. Reading points is a
/// nicety on every page that shows them, so a failed read gives nothing rather than an error.
/// </summary>
public sealed class ResumeSpots(IResumeStore store, IJSRuntime js, TimeProvider time)
{
    private string? device;

    /// <summary>This device's label: "desktop window", "phone" or "browser".</summary>
    public async Task<string> DeviceAsync()
    {
        if (device is null)
        {
            try
            {
                await using var module = await js.InvokeAsync<IJSObjectReference>("import", "./_content/Trove.UI/desktop.js");
                var traits = await module.InvokeAsync<DeviceTraits>("device");
                device = ResumeRules.DeviceLabel(traits.DesktopWindow, traits.MobileAgent, traits.NarrowTouch);
            }
            catch (Exception)
            {
                // No script (offline with no saved copy, or no interop): call it a browser.
                device = ResumeRules.Browser;
            }
        }

        return device;
    }

    /// <summary>Every point, by kind and item id; empty when they couldn't be read.</summary>
    public async Task<Dictionary<(ResumeKind Kind, string ItemId), ResumePoint>> AllAsync()
    {
        try
        {
            var all = await store.GetAllAsync();
            return all.Points
                .GroupBy(p => (p.Kind, p.ItemId))
                .ToDictionary(g => g.Key, g => g.Aggregate((a, b) => ResumeRules.Newest(a, b)!));
        }
        catch (Exception ex) when (IsReadFailure(ex))
        {
            return [];
        }
    }

    /// <summary>Every point of one kind, by item id; empty when they couldn't be read.</summary>
    public async Task<Dictionary<string, ResumePoint>> OfKindAsync(ResumeKind kind) =>
        (await AllAsync()).Where(p => p.Key.Kind == kind).ToDictionary(p => p.Key.ItemId, p => p.Value);

    /// <summary>
    /// One item's point, or null when there's none or it couldn't be read. It comes from the whole list, not the
    /// item's own route: that answers 404 when there's no spot, which the service worker doesn't keep, so offline a
    /// page would wait on it until the request timed out. The list answers 200 and has a saved copy.
    /// </summary>
    public async Task<ResumePoint?> GetAsync(ResumeKind kind, string itemId) =>
        (await AllAsync()).GetValueOrDefault((kind, itemId));

    /// <summary>
    /// One item's point as CORA has it now, or null when there's none. Unlike <see cref="GetAsync"/> it throws when it
    /// can't be read, for an Undo that must not act on a guess.
    /// </summary>
    public async Task<ResumePoint?> CurrentAsync(ResumeKind kind, string itemId)
    {
        var all = await store.GetAllAsync();
        return all.Points
            .Where(p => p.Kind == kind && p.ItemId == itemId)
            .Aggregate((ResumePoint?)null, (a, b) => ResumeRules.Newest(a, b));
    }

    /// <summary>
    /// Saves a spot taken now on this device. Throws as the store does, for a page that says why. An undo passes the
    /// spot's own time and device, so it comes back as it was.
    /// </summary>
    public async Task<SaveResumeResult> SaveAsync(ResumeKind kind, string itemId, ResumeUnit unit, decimal value, DateTimeOffset? at = null, string? device = null) =>
        await store.SaveAsync(kind, itemId, new SaveResumeRequest(unit, value, at ?? time.GetUtcNow(), device ?? await DeviceAsync()));

    /// <summary>Saves a spot when it can; null when it didn't save. For the player's background saves and undo.</summary>
    public async Task<SaveResumeResult?> TrySaveAsync(ResumeKind kind, string itemId, ResumeUnit unit, decimal value, DateTimeOffset? at = null, string? device = null)
    {
        try
        {
            return await SaveAsync(kind, itemId, unit, value, at, device);
        }
        catch (Exception ex) when (IsReadFailure(ex) || ex is ArgumentException or KeyNotFoundException)
        {
            return null;
        }
    }

    public Task DeleteAsync(ResumeKind kind, string itemId) => store.DeleteAsync(kind, itemId);

    /// <summary>Deletes when it can, for clean-up after a change that already saved.</summary>
    public async Task TryDeleteAsync(ResumeKind kind, string itemId)
    {
        try
        {
            await store.DeleteAsync(kind, itemId);
        }
        catch (Exception ex) when (IsReadFailure(ex))
        {
        }
    }

    private static bool IsReadFailure(Exception ex) =>
        ex is HttpRequestException or InvalidOperationException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException;

    private sealed record DeviceTraits(bool DesktopWindow, bool MobileAgent, bool NarrowTouch);
}
