using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DarkSouls.Reader;

/// <summary>What the server says of a challenge: the rules this program can judge by itself.</summary>
/// <param name="Code">the challenge, in the one form its code has</param>
/// <param name="Rules">how many rules it has in all</param>
public sealed record ChallengeLimits(string Code, int Rules, int? Deaths, IReadOnlyDictionary<string, int> Attempts)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(45);

    private sealed record Problem(Dictionary<string, string[]>? Errors);

    /// <summary>How many of the rules are judged here.</summary>
    public int Watched => (Deaths == null ? 0 : 1) + Attempts.Count;

    public Limits Limits => new(Deaths, Attempts);

    /// <exception cref="FormatException">when the server knows no such challenge</exception>
    /// <exception cref="HttpRequestException">when the server cannot be reached, or does not answer as it should</exception>
    public static async Task<ChallengeLimits> Read(Uri server, string code, CancellationToken stopping)
    {
        using var http = new HttpClient { Timeout = Patience };
        try
        {
            using var answer = await http.GetAsync(new Uri(Http(server), $"/api/live/limits/{Uri.EscapeDataString(code)}"), stopping);
            if (answer.StatusCode == HttpStatusCode.BadRequest)
            {
                var problem = await answer.Content.ReadFromJsonAsync<Problem>(stopping);
                throw new FormatException(string.Join(" ", problem?.Errors?.Values.SelectMany(e => e) ?? ["not a challenge code"]));
            }

            answer.EnsureSuccessStatusCode();
            var limits = await answer.Content.ReadFromJsonAsync<ChallengeLimits>(stopping);
            return limits is { Code: not null, Attempts: not null } ? limits : throw new HttpRequestException("the server answered something else");
        }
        catch (Exception error) when (error is JsonException || error is TaskCanceledException && !stopping.IsCancellationRequested)
        {
            throw new HttpRequestException("the server did not answer as it should", error);
        }
    }

    /// <summary>The page to watch a run on.</summary>
    public static Uri PageOf(Uri server, Guid run) => new(Http(server), $"/live/{run}");

    private static Uri Http(Uri server) => new UriBuilder(server) { Scheme = server.Scheme == "wss" ? "https" : "http" }.Uri;
}
