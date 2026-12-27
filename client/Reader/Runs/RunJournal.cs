using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DarkSouls.Reader.Runs;

/// <summary>
/// A run's events on disk, written before anything is sent, so neither a crash nor a lost connection loses one. The first line holds the
/// run's id and key; each of the others, an event. One program at a time has it open.
/// </summary>
public sealed class RunJournal : IDisposable
{
    private sealed record Header(Guid Run, string Key);

    private readonly FileStream file;
    private readonly List<RunEvent> events = [];
    private readonly SemaphoreSlim added = new(0);

    private RunJournal(FileStream file, Header header)
    {
        this.file = file;
        Run = header.Run;
        Key = header.Key;
    }

    public Guid Run { get; }

    public string Key { get; }

    public int Count
    {
        get
        {
            lock (events) return events.Count;
        }
    }

    public bool HasEnded => After(Count - 1) is [RunEvent.Ended];

    public static string PathOf(string folder, Guid run) => Path.Combine(folder, $"{run}.jsonl");

    public static RunJournal Create(string folder)
    {
        Directory.CreateDirectory(folder);
        var header = new Header(Guid.CreateVersion7(), Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)));
        var journal = new RunJournal(new FileStream(PathOf(folder, header.Run), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read), header);
        journal.WriteLine(JsonSerializer.Serialize(header));
        return journal;
    }

    /// <summary>Goes on with a run. A last line cut short by a crash was never sent, and is dropped.</summary>
    public static RunJournal Open(string folder, Guid run)
    {
        var file = new FileStream(PathOf(folder, run), FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        try
        {
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            var whole = Array.LastIndexOf(bytes, (byte)'\n') + 1;
            var lines = Encoding.UTF8.GetString(bytes, 0, whole).Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) throw new JsonException("the file is empty");
            var journal = new RunJournal(file, JsonSerializer.Deserialize<Header>(lines[0])!);
            foreach (var line in lines.Skip(1))
            {
                var next = RunJson.ReadEvent(line);
                if (next.Number != journal.events.Count + 1) throw new JsonException($"event {journal.events.Count + 1} is missing");
                journal.events.Add(next);
            }

            file.SetLength(whole);
            file.Position = whole;
            return journal;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    public void Add(RunEvent next)
    {
        lock (events)
        {
            if (next.Number != events.Count + 1) throw new ArgumentException($"event {events.Count + 1} comes next, not {next.Number}", nameof(next));
            WriteLine(RunJson.Write(next));
            events.Add(next);
        }

        added.Release();
    }

    /// <summary>The events after a number: at most what fits in one message.</summary>
    public IReadOnlyList<RunEvent> After(int number)
    {
        lock (events) return events.Skip(Math.Max(0, number)).Take(RunMessage.MaxEvents).ToList();
    }

    public async Task WaitBeyond(int number, CancellationToken stopping)
    {
        while (Count <= number) await added.WaitAsync(stopping);
    }

    public void Dispose() => file.Dispose();

    private void WriteLine(string text)
    {
        file.Write(Encoding.UTF8.GetBytes(text + "\n"));
        file.Flush(true);
    }
}
