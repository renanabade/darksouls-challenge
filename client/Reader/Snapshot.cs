namespace DarkSouls.Reader;

/// <summary>A map of the game, as its files name it: m10_01.</summary>
public readonly record struct MapId(byte World, byte Block)
{
    public override string ToString() => $"m{World:D2}_{Block:D2}";
}

/// <summary>What was read of the game at one moment, with a character loaded and nothing made of it yet.</summary>
/// <param name="Deaths">the character's deaths, as the game itself counts them</param>
/// <param name="Flags">every event flag, as the game packs them</param>
public sealed record Frame(int Deaths, int Health, MapId Map, float X, float Y, float Z, byte[] Flags);

/// <summary>What a frame means.</summary>
/// <param name="Defeated">the ids of the bosses already defeated</param>
/// <param name="Fighting">the ids of the bosses, not defeated, whose fight has begun</param>
/// <param name="Captured">whether Seath has taken the character to the cell, which the first time takes a death that does not count</param>
public sealed record Snapshot(int Deaths, int Health, MapId Map, IReadOnlySet<string> Defeated, IReadOnlySet<string> Fighting, bool Captured = true)
{
    private const int CapturedFlag = 11700000;

    public static Snapshot Of(Frame frame)
    {
        var defeated = GameData.Bosses.Where(b => EventFlags.IsOn(frame.Flags, b.Flag)).Select(b => b.Id).ToHashSet();
        var fighting = GameData.Fights.Where(f => !defeated.Contains(f.Key) && EventFlags.IsOn(frame.Flags, f.Value)).Select(f => f.Key).ToHashSet();
        return new Snapshot(frame.Deaths, frame.Health, frame.Map, defeated, fighting, EventFlags.IsOn(frame.Flags, CapturedFlag));
    }
}
