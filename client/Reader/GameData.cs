using System.Text.Json;

namespace DarkSouls.Reader;

public sealed record Boss(string Id, string Name, int Flag);

public sealed record Area(string Id, string Name, int PlaceNameId);

/// <summary>What the reader needs from data/ds1, built into it.</summary>
public static class GameData
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<Boss> Bosses { get; } = Load<List<Boss>>("bosses.json");

    public static IReadOnlyList<Area> Areas { get; } = Load<List<Area>>("areas.json");

    /// <summary>The flag that is on while a boss is fought, by the boss's id.</summary>
    public static IReadOnlyDictionary<string, int> Fights { get; } = Load<FightFlags>("fights.json").Flags;

    public static string BossName(string id) => Bosses.FirstOrDefault(b => b.Id == id)?.Name ?? id;

    /// <summary>The areas a map holds. A place name's number begins with its map's: 1010 and 1011 are both in m10_01.</summary>
    public static IReadOnlyList<Area> AreasOf(MapId map) => Areas.Where(a => a.PlaceNameId / 10 == map.World * 10 + map.Block).ToList();

    private sealed record FightFlags(Dictionary<string, int> Flags);

    private static T Load<T>(string name)
    {
        using var stream = typeof(GameData).Assembly.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<T>(stream, Options)!;
    }
}
