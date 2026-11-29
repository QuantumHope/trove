using System.Net.Http.Json;
using System.Text.Json;

namespace Trove.Desktop.Services;

/// <summary>What a check of a CORA address found.</summary>
public enum ProbeResult
{
    /// <summary>CORA answered and serves Trove.</summary>
    Ready,

    /// <summary>Something answered, but not with Trove (the module is off, or it isn't CORA).</summary>
    NoTrove,

    /// <summary>Nothing answered in time, or only the proxy in front of CORA did.</summary>
    Unreachable,
}

public interface ICoraProbe
{
    Task<ProbeResult> CheckAsync(string origin, CancellationToken cancellationToken = default);
}

/// <summary>
/// Asks for Trove's web app manifest, which CORA serves without sign-in. It answers quickly and says "Trove" by name,
/// so a wrong address that happens to be a web server isn't taken for CORA.
/// </summary>
public sealed class CoraProbe(HttpClient http) : ICoraProbe
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    public async Task<ProbeResult> CheckAsync(string origin, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var response = await http.GetAsync(new Uri(ShellRoutes.TrovePage(new Uri(origin)), "manifest.webmanifest"), timeout.Token);
            if ((int)response.StatusCode is 502 or 503 or 504
                && response.Content.Headers.ContentType?.MediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) != true)
            {
                // The proxy in front of CORA (tailscale serve) answers, but CORA behind it doesn't. CORA's own 502 is a
                // JSON problem, and means CORA answered: that one falls through to NoTrove.
                return ProbeResult.Unreachable;
            }

            if (!response.IsSuccessStatusCode)
            {
                return ProbeResult.NoTrove;
            }

            var manifest = await response.Content.ReadFromJsonAsync<JsonElement>(timeout.Token);
            return manifest.ValueKind == JsonValueKind.Object
                   && manifest.TryGetProperty("name", out var name)
                   && name.ValueKind == JsonValueKind.String && name.GetString() == "Trove"
                ? ProbeResult.Ready
                : ProbeResult.NoTrove;
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return ProbeResult.NoTrove;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Refused, timed out, or cut off mid-answer (HttpIOException): nothing usable answered.
            return ProbeResult.Unreachable;
        }
    }
}
