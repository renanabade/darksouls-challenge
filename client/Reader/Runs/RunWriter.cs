namespace DarkSouls.Reader.Runs;

/// <summary>Turns what is observed into the events of a run, with the judge's count, and ends the run when it is over.</summary>
public sealed class RunWriter
{
    private const string LastBoss = "gwyn-lord-of-cinder";

    private readonly RunJournal journal;
    private readonly Judge judge;
    private readonly Func<DateTime> now;
    private int deaths;
    private string? map;

    private RunWriter(RunJournal journal, Judge judge, Func<DateTime> now)
    {
        this.journal = journal;
        this.judge = judge;
        this.now = now;
        deaths = judge.Deaths;
    }

    public static RunWriter Begin(RunJournal journal, Judge judge, string code, RunEvent.Sources source, Func<DateTime>? now = null)
    {
        var writer = new RunWriter(journal, judge, now ?? (() => DateTime.UtcNow));
        writer.Add((number, at) => new RunEvent.Started(number, at, code, RunEvent.Modes.Observe, source));
        return writer;
    }

    /// <summary>Goes on after the program was closed. A fight it was closed in counts as left.</summary>
    public static RunWriter Resume(RunJournal journal, Judge judge, Func<DateTime>? now = null)
    {
        var open = new SortedSet<string>();
        string? lastMap = null;
        for (var from = 0; from < journal.Count; from += RunMessage.MaxEvents)
        {
            foreach (var past in journal.After(from))
            {
                switch (past)
                {
                    case RunEvent.Death death:
                        judge.See(new Observation.Died(death.Deaths, death.Deaths - judge.Deaths, false));
                        break;
                    case RunEvent.FightStarted(_, _, var boss):
                        open.Add(boss);
                        judge.See(new Observation.FightStarted(boss));
                        break;
                    case RunEvent.FightLost(_, _, var boss):
                        open.Remove(boss);
                        judge.See(new Observation.FightLost(boss));
                        break;
                    case RunEvent.FightEscaped(_, _, var boss):
                        open.Remove(boss);
                        judge.See(new Observation.FightEscaped(boss));
                        break;
                    case RunEvent.BossDefeated(_, _, var boss):
                        open.Remove(boss);
                        break;
                    case RunEvent.MapEntered(_, _, var entered):
                        lastMap = entered;
                        break;
                }
            }
        }

        var writer = new RunWriter(journal, judge, now ?? (() => DateTime.UtcNow)) { map = lastMap };
        foreach (var boss in open)
        {
            var left = new Observation.FightLost(boss);
            judge.See(left);
            writer.See(left);
        }

        return writer;
    }

    /// <summary>To be called after the judge has seen the same.</summary>
    public void See(Observation observation)
    {
        if (journal.HasEnded) return;
        switch (observation)
        {
            case Observation.Loaded(var state):
                Enter(state.Map);
                break;
            case Observation.MapEntered(var entered):
                Enter(entered);
                break;
            case Observation.FightStarted(var boss):
                Add((number, at) => new RunEvent.FightStarted(number, at, boss));
                break;
            case Observation.FightLost(var boss):
                Add((number, at) => new RunEvent.FightLost(number, at, boss));
                break;
            case Observation.FightEscaped(var boss):
                Add((number, at) => new RunEvent.FightEscaped(number, at, boss));
                break;
            case Observation.BossDefeated(var boss):
                Add((number, at) => new RunEvent.BossDefeated(number, at, boss));
                break;
        }

        if (judge.Deaths > deaths)
        {
            deaths = judge.Deaths;
            Add((number, at) => new RunEvent.Death(number, at, deaths));
        }

        if (judge.Failure != null) End(RunEvent.Outcomes.Failed);
        else if (observation is Observation.BossDefeated(LastBoss)) End(RunEvent.Outcomes.Finished);
    }

    private void Enter(MapId entered)
    {
        if (entered.ToString() == map) return;
        map = entered.ToString();
        Add((number, at) => new RunEvent.MapEntered(number, at, entered.ToString()));
    }

    private void End(RunEvent.Outcomes outcome) => Add((number, at) => new RunEvent.Ended(number, at, outcome));

    private void Add(Func<int, DateTime, RunEvent> next) => journal.Add(next(journal.Count + 1, now()));
}
