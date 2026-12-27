namespace DarkSouls.Reader;

/// <summary>The limits of a challenge that end a run.</summary>
/// <param name="Deaths">how many deaths the run may have (the order "run-lives"), or null for no limit: the next one ends it</param>
/// <param name="Attempts">how many fights may be started against a boss (the order "counted-attempts"), by the boss's id</param>
public sealed record Limits(int? Deaths, IReadOnlyDictionary<string, int> Attempts)
{
    public static readonly Limits None = new(null, new Dictionary<string, int>());

    /// <summary>These, and the others where these say nothing.</summary>
    public Limits Over(Limits others) =>
        new(Deaths ?? others.Deaths, others.Attempts.Concat(Attempts).GroupBy(a => a.Key).ToDictionary(a => a.Key, a => a.Last().Value));
}

/// <summary>Counts what happens in a run and says when it has failed. An attempt is a fight started, however it ends, as the manual says; only one fled as the game means it is none.</summary>
public sealed class Judge(Limits limits)
{
    private readonly Dictionary<string, int> attempts = [];

    public int Deaths { get; private set; }

    /// <summary>Why the run has failed, or null while it goes on. The first reason stays, and the counting goes on.</summary>
    public string? Failure { get; private set; }

    public int AttemptsAgainst(string boss) => attempts.GetValueOrDefault(boss);

    public void See(Observation observation)
    {
        switch (observation)
        {
            case Observation.Died { MayBeScripted: false } died:
                Deaths += died.New;
                if (Deaths > limits.Deaths) Failure ??= $"{Deaths} deaths, and the run allows {limits.Deaths}";
                break;
            case Observation.FightStarted(var boss):
                attempts[boss] = AttemptsAgainst(boss) + 1;
                break;
            case Observation.FightEscaped(var boss):
                attempts[boss] = AttemptsAgainst(boss) - 1;
                break;
            case Observation.FightLost(var boss) when limits.Attempts.TryGetValue(boss, out var allowed) && AttemptsAgainst(boss) >= allowed:
                Failure ??= $"attempt {AttemptsAgainst(boss)} of {allowed} against {GameData.BossName(boss)} was lost";
                break;
        }
    }
}
