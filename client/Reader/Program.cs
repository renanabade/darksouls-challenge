using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using DarkSouls.Reader;
using DarkSouls.Reader.Runs;

const string ProcessName = "DarkSoulsRemastered";
var retry = TimeSpan.FromSeconds(3);

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, pressed) =>
{
    pressed.Cancel = true;
    stopping.Cancel();
};

// Opened with a double click: it asks, and the window stays to be read.
var alone = args.Length == 0 && !Console.IsInputRedirected;
Arguments asked;
ChallengeLimits? challenge = null;
try
{
    asked = Arguments.Parse(args);
    if (alone && await AskForChallenge() is { } chosen)
    {
        challenge = chosen;
        asked = asked with { Code = chosen.Code, Server = Arguments.PublicServer };
    }
}
catch (OperationCanceledException)
{
    return 0;
}
catch (FormatException error)
{
    Console.Error.WriteLine($"{error.Message}\n\n{Arguments.Usage}");
    return 2;
}

// A new file only: a recording is never written over.
using var file = asked.Record == null ? null : new StreamWriter(new FileStream(asked.Record, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
var recorder = file == null ? null : new Recorder(file);
var clock = Stopwatch.StartNew();
TimeSpan? replayedAt = null;

var runs = asked.Runs ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "darksouls-challenge", "runs");
RunJournal? journal;
try
{
    // Before a run is made: one judged without its limits would be wrong.
    if (asked is { Code: { } code, Server: { } from } && challenge == null)
    {
        challenge = await ChallengeLimits.Read(from, code, stopping.Token);
        asked = asked with { Code = challenge.Code };
    }

    journal = asked.Resume is { } id ? RunJournal.Open(runs, id) : asked.Code != null ? RunJournal.Create(runs) : null;
}
catch (OperationCanceledException)
{
    return 0;
}
catch (Exception error) when (error is FormatException or HttpRequestException)
{
    Console.Error.WriteLine($"Cannot read that challenge: {error.Message}");
    return 2;
}
catch (Exception error) when (error is IOException or JsonException)
{
    Console.Error.WriteLine($"Cannot go on with that run: {error.Message}");
    return 2;
}

using var _ = journal;
if (journal != null && asked.Resume != null && asked.Server != null && journal.After(0) is [RunEvent.Started started, ..])
{
    try
    {
        challenge = await ChallengeLimits.Read(asked.Server, started.Code, stopping.Token);
    }
    catch (Exception error) when (error is FormatException or HttpRequestException)
    {
        Console.Error.WriteLine($"Cannot read the limits of that run's challenge: {error.Message}");
        return 2;
    }
}

var limits = challenge == null ? asked.Limits : asked.Limits.Over(challenge.Limits);
var judge = new Judge(limits);
if (challenge != null) Say($"Challenge {challenge.Code}: {Told(limits)} It has {challenge.Rules} rules, and this program watches {challenge.Watched}: the others are yours to keep.");

// Only what is read from the game as it is played counts as the game.
var source = asked.Replay == null && asked.Simulate == null ? RunEvent.Sources.Game : RunEvent.Sources.Simulator;
var run = journal == null ? null
    : asked.Resume != null ? RunWriter.Resume(journal, judge)
    : RunWriter.Begin(journal, judge, asked.Code!, source);
var session = new Session(judge, Say, run);
if (journal != null) Say($"Run {journal.Run}, kept in {runs}.");

var sending = journal != null && asked.Server != null ? new RunSender(journal, asked.Server, Say).Send(stopping.Token) : null;
if (sending != null) Say($"To watch: {ChallengeLimits.PageOf(asked.Server!, journal!.Run)}");

try
{
    if (asked.Replay != null)
    {
        foreach (var (at, frame) in Recording.Read(File.ReadLines(asked.Replay)))
        {
            replayedAt = at;
            session.See(frame);
        }

        return 0;
    }

    if (asked.Simulate is { } seed)
    {
        foreach (var frame in FakeGame.Play(seed))
        {
            session.See(frame);
            if (journal?.HasEnded == true) break;
            await Task.Delay(Recording.Look, stopping.Token);
        }

        return sending == null || !journal!.HasEnded || await sending ? 0 : 1;
    }

    while (true)
    {
        Say("Waiting for the game. Play offline. Ctrl+C stops.");
        using var game = await FindGame();
        if (await Watch(game)) continue;
        if (alone)
        {
            Console.WriteLine("Press Enter to close.");
            Console.ReadLine();
        }

        return 1;
    }
}
catch (OperationCanceledException)
{
    return 0;
}

// Null when the player only wants to look.
async Task<ChallengeLimits?> AskForChallenge()
{
    while (true)
    {
        Console.Write("Challenge code (or Enter to watch the game without one): ");
        var code = Console.ReadLine()?.Trim();
        stopping.Token.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(code)) return null;
        Console.WriteLine("Reading the challenge. The server may take a few seconds to wake...");
        try
        {
            return await ChallengeLimits.Read(Arguments.PublicServer, code, stopping.Token);
        }
        catch (Exception error) when (error is FormatException or HttpRequestException)
        {
            Console.WriteLine($"Cannot read that challenge: {error.Message}");
        }
    }
}

static string Told(Limits limits)
{
    var told = limits.Attempts.Select(a => $"{a.Value} attempt{(a.Value == 1 ? "" : "s")} against {GameData.BossName(a.Key)}").ToList();
    if (limits.Deaths is { } deaths) told.Insert(0, $"{deaths} death{(deaths == 1 ? "" : "s")}");
    return told.Count == 0 ? "no limit of deaths or attempts." : $"{string.Join(", ", told)}.";
}

async Task<Process> FindGame()
{
    while (true)
    {
        var found = Process.GetProcessesByName(ProcessName).FirstOrDefault();
        if (found != null) return found;
        await Task.Delay(retry, stopping.Token);
    }
}

// Returns false when it must not go on.
async Task<bool> Watch(Process game)
{
    ProcessMemory memory;
    try
    {
        memory = ProcessMemory.Open(game);
    }
    catch (Exception error) when (error is Win32Exception or InvalidOperationException)
    {
        Say($"Could not open the game: {error.Message}");
        await Task.Delay(retry, stopping.Token);
        return true;
    }

    using (memory)
    {
        var (reader, missing) = GameReader.Attach(memory);
        for (var tries = 1; reader == null && !game.HasExited; tries++)
        {
            if (tries == 10)
            {
                Say($"This does not look like the version this reader knows. Not found: {string.Join(", ", missing)}.");
                return false;
            }

            await Task.Delay(retry, stopping.Token);
            (reader, missing) = GameReader.Attach(memory);
        }

        if (reader == null) return true;
        Say("Connected, reading only.");
        (byte?, byte?)? lastMarks = null;
        while (!game.HasExited)
        {
            var marks = reader.OnlineMarks();
            var online = marks.Beside is > 0 || marks.Through is > 0;
            if (marks != lastMarks)
            {
                Say($"Online marks: beside {Shown(marks.Beside)}, through {Shown(marks.Through)}. {(online ? "Paused: it may be online." : "Watching.")}");
                lastMarks = marks;
            }

            // While it may be online, the character is not even read.
            See(online ? null : reader.Read());
            await Task.Delay(Recording.Look, stopping.Token);
        }

        See(null);
        Say("The game closed.");
        return true;
    }
}

void See(Frame? frame)
{
    recorder?.Write(clock.Elapsed, frame);
    session.See(frame);
}

static string Shown(byte? mark) => mark?.ToString() ?? "none";

void Say(string text) => Console.WriteLine($"{(replayedAt is { } at ? at.ToString(@"hh\:mm\:ss\.f") : DateTime.Now.ToString("HH:mm:ss"))}  {text}");
