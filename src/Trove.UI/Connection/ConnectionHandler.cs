namespace Trove.UI.Connection;

/// <summary>
/// Sits under the CORA handler and tells <see cref="ConnectionStatus"/> what each answer was: CORA itself, or the
/// service worker's saved copy. A call that reaches nothing (no status code at all) marks Trove offline and says so in
/// words a person can act on, since the browser's own message is "TypeError: Failed to fetch".
/// </summary>
public sealed class ConnectionHandler(ConnectionStatus status) : DelegatingHandler
{
    /// <summary>After a write: the pages put "That change didn't save." in front of it.</summary>
    public const string ChangeNotSaved = "CORA can't be reached right now. Try again once you're back online.";

    /// <summary>After a read with no saved copy to answer it.</summary>
    public const string NothingSaved = "CORA can't be reached right now, and this device has no saved copy of this yet.";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested
                                   && (ex is HttpRequestException { StatusCode: null } or OperationCanceledException))
        {
            // Nothing answered: refused, or (with the caller still waiting) HttpClient's own timeout ran out.
            status.Unreachable();
            throw new HttpRequestException(request.Method == HttpMethod.Get ? NothingSaved : ChangeNotSaved, ex);
        }

        if (IsProxyFailure(response))
        {
            // The proxy in front of CORA answered for it, and nothing saved could stand in (the service worker would
            // have answered with that instead).
            response.Dispose();
            status.Unreachable();
            throw new HttpRequestException(request.Method == HttpMethod.Get ? NothingSaved : ChangeNotSaved);
        }

        status.Observe(response);
        return response;
    }

    /// <summary>
    /// A 502, 503 or 504 that isn't one of CORA's JSON problems comes from the proxy in front of CORA (tailscale serve):
    /// CORA itself didn't answer. CORA's own 502, when the Trove module is down, is JSON and passes through.
    /// </summary>
    public static bool IsProxyFailure(HttpResponseMessage response) =>
        (int)response.StatusCode is 502 or 503 or 504
        && response.Content.Headers.ContentType?.MediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) != true;
}
