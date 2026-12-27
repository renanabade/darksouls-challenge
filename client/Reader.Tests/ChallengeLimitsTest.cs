using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DarkSouls.Reader.Tests;

public sealed class ChallengeLimitsTest : IDisposable
{
    private readonly HttpListener listener = new();
    private readonly Uri server;

    public ChallengeLimitsTest()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        server = new Uri($"ws://localhost:{port}");
        listener.Prefixes.Add($"http://localhost:{port}/");
        listener.Start();
    }

    public void Dispose() => listener.Close();

    /// <summary>Answers one request, and returns the path it asked for.</summary>
    private async Task<string> Answer(int status, string body)
    {
        var context = await listener.GetContextAsync();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
        context.Response.Close();
        return context.Request.Url!.AbsolutePath;
    }

    [Fact]
    public async Task Reads_what_the_challenge_allows()
    {
        var asked = Answer(200, """{"code":"ds1.8.07-X","rules":18,"deaths":7,"attempts":{"pinwheel":3}}""");
        var read = await ChallengeLimits.Read(server, "DS1.8.07-x", CancellationToken.None);
        Assert.Equal("/api/live/limits/DS1.8.07-x", await asked);
        Assert.Equal(("ds1.8.07-X", 18, 2), (read.Code, read.Rules, read.Watched));
        Assert.Equal((7, 3), (read.Limits.Deaths, read.Limits.Attempts["pinwheel"]));
    }

    [Fact]
    public async Task A_challenge_may_have_no_limits()
    {
        _ = Answer(200, """{"code":"ds1.8.07-X","rules":5,"attempts":{}}""");
        var read = await ChallengeLimits.Read(server, "x", CancellationToken.None);
        Assert.Null(read.Limits.Deaths);
        Assert.Equal(0, read.Watched);
    }

    [Fact]
    public async Task Says_why_a_code_is_refused()
    {
        _ = Answer(400, """{"errors":{"code":["too short"]}}""");
        var refused = await Assert.ThrowsAsync<FormatException>(() => ChallengeLimits.Read(server, "x", CancellationToken.None));
        Assert.Equal("too short", refused.Message);
    }

    [Theory]
    [InlineData(503, "")]
    [InlineData(200, "{}")]
    [InlineData(200, "<html>")]
    public async Task Any_other_answer_is_trouble_with_the_server(int status, string body)
    {
        _ = Answer(status, body);
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => ChallengeLimits.Read(server, "x", CancellationToken.None));
    }

    [Fact]
    public void What_the_player_asks_for_goes_before_the_challenge()
    {
        var asked = new Limits(null, new Dictionary<string, int> { ["pinwheel"] = 5 });
        var both = asked.Over(new Limits(7, new Dictionary<string, int> { ["pinwheel"] = 3, ["capra-demon"] = 1 }));
        Assert.Equal((7, 5, 1), (both.Deaths, both.Attempts["pinwheel"], both.Attempts["capra-demon"]));
    }

    [Fact]
    public void The_page_to_watch_is_on_the_same_site() =>
        Assert.Equal(
            "https://example.test/live/00000000-0000-0000-0000-000000000000",
            ChallengeLimits.PageOf(new Uri("wss://example.test"), Guid.Empty).ToString());
}
