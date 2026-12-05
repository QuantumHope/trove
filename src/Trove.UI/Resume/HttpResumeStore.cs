using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trove.Core.Resume;

namespace Trove.UI.Resume;

/// <summary>Resume points through CORA's <c>/trove/api/resume</c> routes.</summary>
public sealed class HttpResumeStore(HttpClient http) : IResumeStore
{
    private const string Root = "api/resume";

    public async Task<ResumePoints> GetAllAsync(CancellationToken cancellationToken = default) =>
        await http.GetFromJsonAsync<ResumePoints>(Root, cancellationToken)
        ?? throw new InvalidOperationException("The server sent no resume points.");

    public async Task<ResumePoint?> GetAsync(ResumeKind kind, string itemId, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(Path(kind, itemId), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ResumePoint>(cancellationToken);
    }

    public async Task<SaveResumeResult> SaveAsync(ResumeKind kind, string itemId, SaveResumeRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PutAsJsonAsync(Path(kind, itemId), request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new KeyNotFoundException("That isn't in Trove any more.");
        }

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            throw new ArgumentException(await ErrorAsync(response, "Trove couldn't keep that spot."));
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SaveResumeResult>(cancellationToken)
            ?? throw new InvalidOperationException("The server sent no resume point.");
    }

    public async Task DeleteAsync(ResumeKind kind, string itemId, CancellationToken cancellationToken = default)
    {
        using var response = await http.DeleteAsync(Path(kind, itemId), cancellationToken);
        // Nothing there is what a delete wants.
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            response.EnsureSuccessStatusCode();
        }
    }

    // The kind goes in the path by its wire name, the same word the JSON uses ("Playthrough", "Article", "Book").
    private static string Path(ResumeKind kind, string itemId) => $"{Root}/{kind}/{Uri.EscapeDataString(itemId)}";

    private static async Task<string> ErrorAsync(HttpResponseMessage response, string fallback)
    {
        try
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return CoraProblems.Detail(body.RootElement) ?? fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }
}
