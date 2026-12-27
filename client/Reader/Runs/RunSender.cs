using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace DarkSouls.Reader.Runs;

/// <summary>
/// Keeps the server up to date with a journal. The server says what it holds, and it sends the rest: after any trouble it only has to
/// connect again.
/// </summary>
public sealed class RunSender(RunJournal journal, Uri server, Action<string> say, TimeSpan? firstWait = null)
{
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(20);

    private sealed class RefusedException(string reason) : Exception(reason);

    /// <summary>Returns when the server holds the end of the run, or will take no more of it.</summary>
    /// <returns>whether the server holds the whole run</returns>
    public async Task<bool> Send(CancellationToken stopping)
    {
        var shortest = firstWait ?? TimeSpan.FromSeconds(1);
        var wait = shortest;
        var lost = false;
        while (true)
        {
            try
            {
                using var socket = new ClientWebSocket();
                await Within(token => socket.ConnectAsync(new Uri(server, "/api/live/play"), token), stopping);
                var through = await Ask(socket, new RunMessage.Hello(RunMessage.Version, journal.Run, journal.Key), stopping);
                say($"Server: connected, it holds {through} of {journal.Count} events.");
                lost = false;
                wait = shortest;
                while (!journal.HasEnded || through < journal.Count)
                {
                    await journal.WaitBeyond(through, stopping);
                    through = await Ask(socket, new RunMessage.Events(journal.After(through)), stopping);
                }

                await Within(token => socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, token), stopping);
                return true;
            }
            catch (RefusedException refused)
            {
                say($"Server: refused the run: {refused.Message}. It goes on here, on disk.");
                return false;
            }
            catch (Exception trouble) when (!stopping.IsCancellationRequested && trouble is WebSocketException or JsonException or OperationCanceledException)
            {
                // The end may have arrived and only the goodbye been lost: connecting again finds out.
                if (!lost) say("Server: cannot be reached. Nothing is lost: it is sent later.");
                lost = true;
            }

            await Task.Delay(wait, stopping);
            wait = TimeSpan.FromTicks(Math.Min(wait.Ticks * 2, LongestWait.Ticks));
        }
    }

    private static async Task<int> Ask(ClientWebSocket socket, RunMessage message, CancellationToken stopping)
    {
        var answer = "";
        await Within(
            async token =>
            {
                await socket.SendAsync(Encoding.UTF8.GetBytes(RunJson.Write(message)), WebSocketMessageType.Text, true, token);
                answer = await Receive(socket, token);
            },
            stopping);
        return RunJson.Read(answer) switch
        {
            RunMessage.Received(var through) => through,
            RunMessage.Refused(var reason) => throw new RefusedException(reason),
            _ => throw new JsonException("the server answered something else"),
        };
    }

    private static async Task<string> Receive(ClientWebSocket socket, CancellationToken token)
    {
        using var whole = new MemoryStream();
        var buffer = new byte[4096];
        while (true)
        {
            var part = await socket.ReceiveAsync(buffer, token);
            if (part.MessageType == WebSocketMessageType.Close) throw new WebSocketException("the server closed the connection");
            whole.Write(buffer, 0, part.Count);
            if (part.EndOfMessage) return Encoding.UTF8.GetString(whole.ToArray());
        }
    }

    private static async Task Within(Func<CancellationToken, Task> work, CancellationToken stopping)
    {
        using var both = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        both.CancelAfter(AnswerTimeout);
        await work(both.Token);
    }
}
