namespace DarkSouls.Reader.Tests;

public class WatcherTest
{
    private static readonly MapId Parish = new(10, 1);
    private static readonly MapId Firelink = new(10, 2);

    private readonly Watcher watcher = new();

    private static Snapshot At(int deaths = 5, int health = 500, MapId? map = null, params string[] defeated) =>
        new(deaths, health, map ?? Parish, defeated.ToHashSet(), new HashSet<string>());

    private static Snapshot Fighting(string boss, int deaths = 5) => At(deaths) with { Fighting = new HashSet<string> { boss } };

    private List<Observation> See(Snapshot? state, int times = 1) =>
        Enumerable.Range(0, times).SelectMany(_ => watcher.See(state)).ToList();

    private void Load(Snapshot state) => Assert.IsType<Observation.Loaded>(Assert.Single(See(state, Watcher.SettledLooks)));

    [Fact]
    public void A_loaded_character_brings_its_past_and_nothing_new()
    {
        Load(At(12, defeated: ["asylum-demon", "taurus-demon"]));
        Assert.Empty(See(At(12, defeated: ["asylum-demon", "taurus-demon"]), 20));
    }

    [Fact]
    public void Parts_that_arrive_while_loading_are_not_news()
    {
        Assert.Empty(See(At(0), 5));
        Assert.Empty(See(At(12), 5));
        var loaded = See(At(12, defeated: ["taurus-demon"]), Watcher.SettledLooks);
        Assert.Equal(12, Assert.IsType<Observation.Loaded>(Assert.Single(loaded)).State.Deaths);
    }

    [Fact]
    public void Two_deaths_count_as_two()
    {
        Load(At(5));
        var seen = new List<Observation>();
        foreach (var total in new[] { 6, 7 })
        {
            seen.AddRange(See(At(total - 1, health: 0), 10));
            seen.AddRange(See(At(total, health: 0), 30));
            seen.AddRange(See(At(total), 30));
        }

        Assert.Equal([6, 7], seen.OfType<Observation.Died>().Select(d => d.Total));
        Assert.Equal(2, seen.OfType<Observation.HealthGone>().Count());
    }

    [Fact]
    public void Leaving_to_the_menu_and_coming_back_is_not_a_death()
    {
        Load(At(5));
        Assert.IsType<Observation.Unloaded>(Assert.Single(See(null, 20)));
        Load(At(5));
        Assert.Empty(See(At(5), 20));
    }

    [Fact]
    public void Another_character_brings_no_deaths_of_its_own()
    {
        Load(At(5));
        See(null);
        Load(At(80, defeated: ["taurus-demon"]));
        Assert.Empty(See(At(80, defeated: ["taurus-demon"]), 20));
    }

    [Fact]
    public void A_new_map_is_seen_once_and_no_map_is_not_a_place()
    {
        Load(At());
        Assert.Empty(See(At(map: new MapId(255, 255)), 5));
        Assert.Equal(new Observation.MapEntered(Firelink), Assert.Single(See(At(map: Firelink), 5)));
        Assert.Empty(See(At(map: new MapId(255, 255)), 5));
        Assert.Empty(See(At(map: Firelink), 5));
    }

    [Fact]
    public void A_boss_is_defeated_once()
    {
        Load(At(defeated: ["asylum-demon"]));
        Assert.Equal(new Observation.BossDefeated("bell-gargoyles"), Assert.Single(See(At(defeated: ["asylum-demon", "bell-gargoyles"]), 10)));
    }

    [Fact]
    public void Each_fight_begun_is_an_attempt_and_dying_loses_it()
    {
        Load(At(5));
        Assert.Equal([new Observation.FightStarted("taurus-demon")], See(Fighting("taurus-demon"), 50));
        Assert.Equal([new Observation.Died(6, 1, false), new Observation.FightLost("taurus-demon")], See(Fighting("taurus-demon", 6), 50));
        Assert.Empty(See(At(6), 50));
        Assert.Equal([new Observation.FightStarted("taurus-demon")], See(Fighting("taurus-demon", 6), 50));
    }

    [Fact]
    public void Leaving_the_game_in_a_fight_loses_it()
    {
        Load(At());
        See(Fighting("taurus-demon"));
        Assert.Equal([new Observation.FightLost("taurus-demon"), new Observation.Unloaded()], See(null, 5));
    }

    [Fact]
    public void Going_away_from_a_fight_loses_it()
    {
        Load(At());
        See(Fighting("taurus-demon"));
        Assert.Equal([new Observation.FightLost("taurus-demon")], See(At(), 100));
    }

    [Fact]
    public void Only_Asylum_Demon_is_fled_from_and_only_alive()
    {
        Load(At());
        See(Fighting("asylum-demon"));
        Assert.Equal([new Observation.FightEscaped("asylum-demon")], See(At(), 100));
        See(Fighting("asylum-demon"));
        Assert.Contains(new Observation.FightLost("asylum-demon"), See(At(health: 0), 100));
        See(At());
        See(Fighting("asylum-demon"));
        Assert.Contains(new Observation.FightLost("asylum-demon"), See(null));
    }

    [Fact]
    public void A_fight_that_ends_just_before_the_boss_is_marked_defeated_is_won()
    {
        Load(At());
        See(Fighting("taurus-demon"));
        Assert.Empty(See(At(), Watcher.LostLooks - 1));
        Assert.Equal([new Observation.BossDefeated("taurus-demon")], See(At(defeated: "taurus-demon"), 100));
    }

    [Fact]
    public void A_mark_already_on_when_the_character_loads_is_not_a_new_attempt()
    {
        Load(Fighting("taurus-demon"));
        Assert.Empty(See(Fighting("taurus-demon"), 50));
    }

    [Fact]
    public void Only_a_death_in_the_archives_before_the_cell_may_be_the_scripted_one()
    {
        var archives = At(5, map: new MapId(17, 0)) with { Captured = false };
        Load(archives);
        Assert.Contains(new Observation.Died(6, 1, true), See(archives with { Deaths = 6 }));
        See(archives with { Deaths = 6, Captured = true });
        Assert.Contains(new Observation.Died(7, 1, false), See(archives with { Deaths = 7, Captured = true }));
    }
}
