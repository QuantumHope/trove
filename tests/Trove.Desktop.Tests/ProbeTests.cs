using System.Net;
using System.Text;
using Trove.Desktop.Services;

namespace Trove.Desktop.Tests;

public sealed class ProbeTests
{
    private const string Cora = "https://cora.example.ts.net";

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"name":"Trove","short_name":"Trove"}""", ProbeResult.Ready)]
    [InlineData(HttpStatusCode.OK, """{"name":"Something else"}""", ProbeResult.NoTrove)]
    [InlineData(HttpStatusCode.OK, """{"name":1}""", ProbeResult.NoTrove)]
    [InlineData(HttpStatusCode.OK, """["Trove"]""", ProbeResult.NoTrove)]
    [InlineData(HttpStatusCode.OK, "<html>not json</html>", ProbeResult.NoTrove)]
    [InlineData(HttpStatusCode.NotFound, "", ProbeResult.NoTrove)]
    [InlineData(HttpStatusCode.BadGateway, "", ProbeResult.Unreachable)]
    [InlineData(HttpStatusCode.BadGateway, """{"title":"The Trove module can't be reached"}""", ProbeResult.NoTrove)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", ProbeResult.Unreachable)]
    [InlineData(HttpStatusCode.GatewayTimeout, "", ProbeResult.Unreachable)]
    public async Task What_the_manifest_says_decides(HttpStatusCode status, string body, ProbeResult expected)
    {
        var probe = new CoraProbe(new HttpClient(new Answer(status, body)));

        Assert.Equal(expected, await probe.CheckAsync(Cora));
    }

    [Fact]
    public async Task Nothing_answering_is_unreachable()
    {
        var probe = new CoraProbe(new HttpClient(new Answer(null, "")));

        Assert.Equal(ProbeResult.Unreachable, await probe.CheckAsync(Cora));
    }

    [Fact]
    public async Task It_asks_for_troves_manifest_on_that_cora()
    {
        var answer = new Answer(HttpStatusCode.OK, """{"name":"Trove"}""");

        await new CoraProbe(new HttpClient(answer)).CheckAsync(Cora);

        Assert.Equal(new Uri(Cora + "/trove/manifest.webmanifest"), answer.Asked);
    }

    private sealed class Answer(HttpStatusCode? status, string body) : HttpMessageHandler
    {
        public Uri? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri;
            return status is { } code
                ? Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, body.StartsWith('{') || body.StartsWith('[') ? "application/json" : "text/plain") })
                : throw new HttpRequestException("No route to host");
        }
    }
}
