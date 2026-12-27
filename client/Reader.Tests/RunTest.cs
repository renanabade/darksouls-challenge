using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using DarkSouls.Reader.Runs;

namespace DarkSouls.Reader.Tests;

public sealed class RunTest : IDisposable
{
    private const string Code = "ds1.8.07-0000000000";

    private readonly string folder = Directory.CreateTempSubdirectory("run-test-").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    private static List<RunEvent> All(RunJournal journal)
    {
        var all = new List<RunEvent>();
        while (all.Count < journal.Count) all.AddRange(journal.After(all.Count));
        return all;
    }

    private static void Play(RunJournal journal, Limits limits, int seed = 1)
    {
        var judge = new Judge(limits);
        var session = new Session(judge, _ => { }, RunWriter.Begin(journal, judge, Code, RunEvent.Sources.Simulator));
        foreach (var frame in FakeGame.Play(seed)) session.See(frame);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_made_up_game_becomes_a_whole_run(int seed)
    {
        using var journal = RunJournal.Create(folder);
        Play(journal, Limits.None, seed);
        var events = All(journal);
        Assert.Equal(8, events.OfType<RunEvent.BossDefeated>().Count());
        Assert.Equal(RunEvent.Outcomes.Finished, Assert.IsType<RunEvent.Ended>(events[^1]).Outcome);
        var lost = events.OfType<RunEvent.FightLost>().Count();
        Assert.Equal(lost, events.OfType<RunEvent.Death>().Count());
        Assert.Equal(lost + 8, events.OfType<RunEvent.FightStarted>().Count());
        Assert.All(events.Chunk(RunMessage.MaxEvents), part => RunJson.Read(RunJson.Write(new RunMessage.Events(part))));
    }

    [Fact]
    public void A_run_over_the_limit_ends_there()
    {
        using var journal = RunJournal.Create(folder);
        Play(journal, new Limits(0, new Dictionary<string, int>()));
        var events = All(journal);
        Assert.Equal(RunEvent.Outcomes.Failed, Assert.IsType<RunEvent.Ended>(events[^1]).Outcome);
        Assert.Single(events.OfType<RunEvent.Death>());
    }

    [Fact]
    public void A_run_goes_on_after_a_crash_in_the_middle_of_a_line_and_of_a_fight()
    {
        var limits = new Limits(null, new Dictionary<string, int> { ["taurus-demon"] = 2 });
        Guid run;
        using (var journal = RunJournal.Create(folder))
        {
            run = journal.Run;
            var judge = new Judge(limits);
            var writer = RunWriter.Begin(journal, judge, Code, RunEvent.Sources.Game);
            foreach (var seen in new Observation[] { new Observation.Died(41, 1, false), new Observation.FightStarted("taurus-demon") })
            {
                judge.See(seen);
                writer.See(seen);
            }
        }

        File.AppendAllText(RunJournal.PathOf(folder, run), "{\"type\":\"dea");
        using var again = RunJournal.Open(folder, run);
        Assert.Equal(3, again.Count);
        var resumed = new Judge(limits);
        var goesOn = RunWriter.Resume(again, resumed);
        Assert.Equal((1, 1), (resumed.Deaths, resumed.AttemptsAgainst("taurus-demon")));
        Assert.IsType<RunEvent.FightLost>(All(again)[^1]);
        foreach (var seen in new Observation[] { new Observation.FightStarted("taurus-demon"), new Observation.FightLost("taurus-demon") })
        {
            resumed.See(seen);
            goesOn.See(seen);
        }

        Assert.True(again.HasEnded);
    }

    [Fact]
    public async Task Everything_arrives_once_though_the_connection_keeps_dropping()
    {
        using var journal = RunJournal.Create(folder);
        using var server = new FlakyServer(journal.Key);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var sending = new RunSender(journal, server.Address, _ => { }, TimeSpan.FromMilliseconds(5)).Send(limit.Token);
        Play(journal, Limits.None);
        Assert.True(await sending);
        Assert.Equal(All(journal), server.Held);
        Assert.True(server.Connections > 3);
    }

    [Fact]
    public async Task A_refused_run_is_not_sent_again()
    {
        using var journal = RunJournal.Create(folder);
        using var server = new FlakyServer("another key");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        Assert.False(await new RunSender(journal, server.Address, _ => { }).Send(limit.Token));
        Assert.Equal(1, server.Connections);
    }

    /// <summary>Drops the connection on every third message, half of the times after storing what came.</summary>
    private sealed class FlakyServer : IDisposable
    {
        private readonly HttpListener listener = new();
        private readonly string key;
        private int messages;

        public FlakyServer(string key)
        {
            this.key = key;
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            Address = new Uri($"ws://localhost:{port}");
            listener.Prefixes.Add($"http://localhost:{port}/");
            listener.Start();
            _ = Task.Run(Serve);
        }

        public Uri Address { get; }

        public List<RunEvent> Held { get; } = [];

        public int Connections { get; private set; }

        public void Dispose() => listener.Close();

        private async Task Serve()
        {
            while (true)
            {
                var context = await listener.GetContextAsync();
                Connections++;
                var socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
                try
                {
                    await Talk(socket);
                }
                catch (WebSocketException)
                {
                    // The client went away.
                }
            }
        }

        private async Task Talk(WebSocket socket)
        {
            var buffer = new byte[64 * 1024];
            while (true)
            {
                var length = 0;
                ValueWebSocketReceiveResult part;
                do
                {
                    part = await socket.ReceiveAsync(buffer.AsMemory(length), default);
                    length += part.Count;
                }
                while (!part.EndOfMessage);
                if (part.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, default);
                    return;
                }

                messages++;
                if (messages % 6 == 3)
                {
                    socket.Abort();
                    return;
                }

                RunMessage answer;
                switch (RunJson.Read(Encoding.UTF8.GetString(buffer, 0, length)))
                {
                    case RunMessage.Hello hello when hello.Key != key:
                        answer = new RunMessage.Refused("this is not the run's key");
                        break;
                    case RunMessage.Events events:
                        foreach (var item in events.Items.Where(i => i.Number == Held.Count + 1)) Held.Add(item);
                        answer = new RunMessage.Received(Held.Count);
                        break;
                    default:
                        answer = new RunMessage.Received(Held.Count);
                        break;
                }

                if (messages % 6 == 0)
                {
                    socket.Abort();
                    return;
                }

                await socket.SendAsync(Encoding.UTF8.GetBytes(RunJson.Write(answer)), WebSocketMessageType.Text, true, default);
            }
        }
    }
}
