using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSouls.Reader;

/// <summary>
/// A session as the reader saw it, one JSON object per line, so it can be judged again without the game. It holds every event flag that
/// changed, known or not. No name of a character or a player is ever read.
/// </summary>
public sealed class Recorder(TextWriter output)
{
    private static readonly byte[] NoFlags = new byte[EventFlags.Size];

    private Frame? last;
    private bool any;

    public void Write(TimeSpan at, Frame? frame)
    {
        if (any && Same(last, frame)) return;
        Recording.Line line;
        if (frame == null)
        {
            line = new Recording.Line((long)at.TotalMilliseconds);
        }
        else
        {
            var changes = EventFlags.Differences(last?.Flags ?? NoFlags, frame.Flags).ToLookup(c => c.On, c => c.Flag);
            line = new Recording.Line((long)at.TotalMilliseconds)
            {
                Deaths = frame.Deaths,
                Health = frame.Health,
                Map = [frame.Map.World, frame.Map.Block],
                Position = float.IsFinite(frame.X + frame.Y + frame.Z) ? [frame.X, frame.Y, frame.Z] : [0, 0, 0],
                On = changes[true].Any() ? [.. changes[true]] : null,
                Off = changes[false].Any() ? [.. changes[false]] : null,
            };
        }

        output.WriteLine(JsonSerializer.Serialize(line, Recording.Options));
        output.Flush();
        last = frame;
        any = true;
    }

    /// <summary>Walking is not worth a line until it is some way.</summary>
    private static bool Same(Frame? a, Frame? b) =>
        a == null || b == null
            ? a == b
            : a.Deaths == b.Deaths && a.Health == b.Health && a.Map == b.Map
                && Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Z - b.Z) < 5
                && a.Flags.AsSpan().SequenceEqual(b.Flags);
}

public static class Recording
{
    public static readonly TimeSpan Look = TimeSpan.FromMilliseconds(100);

    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>Longer than anything the watcher waits for: more equal looks than this change nothing.</summary>
    private const int MostEqualLooks = 50;

    internal sealed record Line(long Ms)
    {
        public int? Deaths { get; init; }

        public int? Health { get; init; }

        public int[]? Map { get; init; }

        public float[]? Position { get; init; }

        public int[]? On { get; init; }

        public int[]? Off { get; init; }
    }

    /// <summary>The looks of a session, one by one, with the equal ones that were not written.</summary>
    public static IEnumerable<(TimeSpan At, Frame? Frame)> Read(IEnumerable<string> lines)
    {
        (TimeSpan At, Frame? Frame)? last = null;
        foreach (var text in lines.Where(l => l.Length > 0))
        {
            var line = JsonSerializer.Deserialize<Line>(text, Options)!;
            var at = TimeSpan.FromMilliseconds(line.Ms);
            if (last is { } before)
            {
                for (var i = 1; i <= MostEqualLooks && before.At + Look * i < at; i++) yield return (before.At + Look * i, before.Frame);
            }

            last = (at, FrameOf(line, last?.Frame));
            yield return last.Value;
        }

        if (last is not { } end) yield break;
        for (var i = 1; i <= MostEqualLooks; i++) yield return (end.At + Look * i, end.Frame);
    }

    private static Frame? FrameOf(Line line, Frame? before)
    {
        if (line.Map == null) return null;
        var flags = before == null ? new byte[EventFlags.Size] : (byte[])before.Flags.Clone();
        foreach (var flag in line.On ?? []) EventFlags.Set(flags, flag, true);
        foreach (var flag in line.Off ?? []) EventFlags.Set(flags, flag, false);
        return new Frame(
            line.Deaths!.Value, line.Health!.Value, new MapId((byte)line.Map[0], (byte)line.Map[1]),
            line.Position![0], line.Position[1], line.Position[2], flags);
    }
}
