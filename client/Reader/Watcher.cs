namespace DarkSouls.Reader;

public abstract record Observation
{
    /// <summary>A character is loaded, and this is where it stands. Nothing here happened now.</summary>
    public sealed record Loaded(Snapshot State) : Observation;

    public sealed record Unloaded : Observation;

    /// <param name="Total">the character's deaths, as the game counts them</param>
    /// <param name="New">how many of them are new: more than one if a look missed some</param>
    /// <param name="MayBeScripted">whether it may be the death the game forces against Seath, which does not count</param>
    public sealed record Died(int Total, int New, bool MayBeScripted) : Observation;

    /// <summary>Health reached zero. Only to check the game's counter against, never to count by.</summary>
    public sealed record HealthGone : Observation;

    public sealed record MapEntered(MapId Map) : Observation;

    /// <summary>A fight against a boss begins: an attempt.</summary>
    public sealed record FightStarted(string Boss) : Observation;

    /// <summary>The fight ended and the boss lives: the player died, went away or left the game.</summary>
    public sealed record FightLost(string Boss) : Observation;

    /// <summary>The player fled from the boss alive where the game means them to: no attempt after all.</summary>
    public sealed record FightEscaped(string Boss) : Observation;

    public sealed record BossDefeated(string Boss) : Observation;
}

/// <summary>Turns what the game looks like, again and again, into what happened.</summary>
public sealed class Watcher
{
    /// <summary>
    /// How many equal looks make a loaded character. While one loads, its parts arrive one by one: without the wait, an old boss would
    /// look like one defeated now.
    /// </summary>
    public const int SettledLooks = 10;

    /// <summary>How long a fight may be off before it is lost: the game may end the fight a moment before it marks the boss defeated.</summary>
    public const int LostLooks = 20;

    /// <summary>Met without a weapon at first, to flee from by a side door. Later the room is closed, so it is only left alive that once.</summary>
    private const string ToFleeFrom = "asylum-demon";

    private static readonly MapId Archives = new(17, 0);

    /// <summary>The fights going on, and for how many looks the game has not shown each.</summary>
    private readonly SortedDictionary<string, int> fights = [];

    private Snapshot? last;
    private Snapshot? candidate;
    private int looks;

    public IReadOnlyList<Observation> See(Snapshot? now)
    {
        if (now == null)
        {
            candidate = null;
            if (last == null) return [];
            last = null;
            return [.. LoseAll(), new Observation.Unloaded()];
        }

        if (last == null) return Settle(now);

        var seen = new List<Observation>();
        foreach (var boss in Added(last.Defeated, now.Defeated))
        {
            fights.Remove(boss);
            seen.Add(new Observation.BossDefeated(boss));
        }

        // While the game moves between maps there may be no map at all: that is not a place.
        var map = GameData.AreasOf(now.Map).Count > 0 ? now.Map : last.Map;
        if (map != last.Map) seen.Add(new Observation.MapEntered(map));
        foreach (var boss in Added(last.Fighting, now.Fighting))
        {
            if (fights.TryAdd(boss, 0)) seen.Add(new Observation.FightStarted(boss));
        }

        if (now.Health <= 0 && last.Health > 0) seen.Add(new Observation.HealthGone());
        if (now.Deaths > last.Deaths)
        {
            seen.Add(new Observation.Died(now.Deaths, now.Deaths - last.Deaths, map == Archives && !last.Captured));
            seen.AddRange(LoseAll());
        }

        foreach (var boss in fights.Keys.ToList())
        {
            fights[boss] = now.Fighting.Contains(boss) ? 0 : fights[boss] + 1;
            if (fights[boss] < LostLooks) continue;
            fights.Remove(boss);
            // The game counts a death some seconds after the health is gone.
            seen.Add(boss == ToFleeFrom && now.Health > 0 ? new Observation.FightEscaped(boss) : new Observation.FightLost(boss));
        }

        last = now with { Map = map };
        return seen;
    }

    private static IEnumerable<string> Added(IReadOnlySet<string> before, IReadOnlySet<string> after) => after.Where(id => !before.Contains(id)).Order();

    private List<Observation> LoseAll()
    {
        var lost = fights.Keys.Select(Observation (boss) => new Observation.FightLost(boss)).ToList();
        fights.Clear();
        return lost;
    }

    private IReadOnlyList<Observation> Settle(Snapshot now)
    {
        var same = candidate != null
            && candidate.Deaths == now.Deaths
            && candidate.Map == now.Map
            && candidate.Defeated.SetEquals(now.Defeated)
            && candidate.Fighting.SetEquals(now.Fighting);
        looks = same ? looks + 1 : 1;
        candidate = now;
        if (looks < SettledLooks || now.Health <= 0 || GameData.AreasOf(now.Map).Count == 0) return [];
        last = now;
        candidate = null;
        return [new Observation.Loaded(now)];
    }
}
