using DarkSouls.Reader.Runs;

namespace DarkSouls.Reader;

/// <summary>Says in words what happens while the game is watched, now or from a recording, and when a run would have failed.</summary>
public sealed class Session(Judge judge, Action<string> say, RunWriter? run = null)
{
    private readonly Watcher watcher = new();

    public void See(Frame? frame)
    {
        foreach (var observation in watcher.See(frame == null ? null : Snapshot.Of(frame)))
        {
            var failedBefore = judge.Failure != null;
            judge.See(observation);
            run?.See(observation);
            say(Describe(observation));
            if (judge.Failure != null && !failedBefore) say($"THE RUN FAILED: {judge.Failure}.");
        }
    }

    private string Describe(Observation observation) => observation switch
    {
        Observation.Loaded(var state) =>
            $"Character loaded: {state.Deaths} deaths, in {Place(state.Map)}. Bosses defeated: "
            + (state.Defeated.Count == 0 ? "none" : string.Join(", ", state.Defeated.Select(GameData.BossName).Order())) + "."
            + (state.Fighting.Count == 0 ? "" : $" Fight marks already on: {string.Join(", ", state.Fighting.Select(GameData.BossName).Order())}."),
        Observation.Unloaded => "Character left.",
        Observation.Died died =>
            $"DEATH. The game counts {died.Total}{(died.New > 1 ? $", {died.New} of them new" : "")}."
            + (died.MayBeScripted ? " It may be the one Seath forces: not counted." : ""),
        Observation.HealthGone => "(health reached zero)",
        Observation.MapEntered(var map) => $"Map: {Place(map)}",
        Observation.FightStarted(var boss) => $"FIGHT: {GameData.BossName(boss)}, attempt {judge.AttemptsAgainst(boss)}",
        Observation.FightLost(var boss) => $"Fight over, not won: {GameData.BossName(boss)}",
        Observation.FightEscaped(var boss) => $"Fled from {GameData.BossName(boss)}, as the game means it: not an attempt",
        Observation.BossDefeated(var boss) => $"BOSS DEFEATED: {GameData.BossName(boss)}",
        _ => observation.ToString(),
    };

    private static string Place(MapId map) => $"{map} ({string.Join(" or ", GameData.AreasOf(map).Select(a => a.Name))})";
}
