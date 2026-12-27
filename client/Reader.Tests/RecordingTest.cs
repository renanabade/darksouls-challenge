namespace DarkSouls.Reader.Tests;

public class RecordingTest
{
    private static Frame At(int deaths, int health, params int[] on)
    {
        var flags = new byte[EventFlags.Size];
        foreach (var flag in on) EventFlags.Set(flags, flag, true);
        return new Frame(deaths, health, new MapId(10, 1), 1, 2, 3, flags);
    }

    [Fact]
    public void A_session_replayed_says_what_it_said_live()
    {
        var fight = GameData.Fights["taurus-demon"];
        (Frame? Frame, int Times)[] looks =
        [
            (null, 30), (At(5, 500, 16), 100), (At(5, 500, 16, fight), 80), (At(5, 0, 16, fight), 20), (At(6, 0, 16, fight), 40), (null, 3),
            (At(6, 500, 16), 200), (At(6, 500, 16, fight), 60), (At(6, 500, 16, fight, 11010901), 90),
        ];
        var text = new StringWriter();
        var recorder = new Recorder(text);
        var live = new List<string>();
        var limits = new Limits(null, new Dictionary<string, int> { ["taurus-demon"] = 1 });
        var session = new Session(new Judge(limits), live.Add);
        var at = TimeSpan.Zero;
        foreach (var frame in looks.SelectMany(l => Enumerable.Repeat(l.Frame, l.Times)))
        {
            recorder.Write(at, frame);
            session.See(frame);
            at += Recording.Look;
        }

        var lines = text.ToString().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(looks.Length, lines.Length);
        var again = new List<string>();
        var replayed = new Session(new Judge(limits), again.Add);
        foreach (var (_, frame) in Recording.Read(lines)) replayed.See(frame);
        Assert.Equal(live, again);
        Assert.Contains(live, l => l.StartsWith("THE RUN FAILED"));
        Assert.Contains(live, l => l.StartsWith("BOSS DEFEATED"));
    }

    /// <summary>Played in the game on 2026-12-27.</summary>
    [Theory]
    [InlineData("asylum-demon", 1, 3, 1)]
    [InlineData("taurus-demon", 6, 3, 0)]
    public void A_session_of_the_game_is_told_as_it_was_played(string boss, int deaths, int attempts, int fled)
    {
        var judge = new Judge(new Limits(null, new Dictionary<string, int> { [boss] = attempts }));
        var said = new List<string>();
        var session = new Session(judge, said.Add);
        foreach (var (_, frame) in Recording.Read(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "sessions", $"{boss}.jsonl")))) session.See(frame);
        Assert.Equal((deaths, attempts, null), (judge.Deaths, judge.AttemptsAgainst(boss), judge.Failure));
        Assert.Equal(fled, said.Count(l => l.StartsWith("Fled")));
        Assert.Single(said, l => l.StartsWith("BOSS DEFEATED"));
        Assert.Single(said, l => l.StartsWith("Map: "));
    }

    [Fact]
    public void Every_flag_that_changed_is_told_by_its_number()
    {
        int[] flags = [0, 16, 742, 9002, 11010901, 11515382, 51810999, 71700031];
        var before = new byte[EventFlags.Size];
        var after = At(0, 1, flags).Flags;
        Assert.Equal(flags.Select(f => (f, true)), EventFlags.Differences(before, after).Order());
        Assert.Equal(flags.Select(f => (f, false)), EventFlags.Differences(after, before).Order());
    }

    [Theory]
    [InlineData("--attempts", "taurus-demon=0")]
    [InlineData("--attempts", "nobody=3")]
    [InlineData("--deaths", "-1")]
    [InlineData("--deaths")]
    [InlineData("--what", "1")]
    [InlineData("--record", "a", "--replay", "b")]
    public void Arguments_that_make_no_sense_are_refused(params string[] args) => Assert.Throws<FormatException>(() => Arguments.Parse(args));

    [Fact]
    public void Arguments_name_the_limits()
    {
        var limits = Arguments.Parse(["--deaths", "4", "--attempts", "taurus-demon=5", "--attempts", "gwyndolin=1"]).Limits;
        Assert.Equal(4, limits.Deaths);
        Assert.Equal((5, 1), (limits.Attempts["taurus-demon"], limits.Attempts["gwyndolin"]));
    }
}
