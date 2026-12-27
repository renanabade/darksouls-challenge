namespace DarkSouls.Reader.Tests;

public class JudgeTest
{
    private static Judge Of(int? deaths = null, params (string Boss, int Allowed)[] attempts) =>
        new(new Limits(deaths, attempts.ToDictionary(a => a.Boss, a => a.Allowed)));

    private static void Lose(Judge judge, string boss)
    {
        judge.See(new Observation.FightStarted(boss));
        judge.See(new Observation.FightLost(boss));
    }

    [Fact]
    public void The_run_fails_when_the_last_attempt_is_lost()
    {
        var judge = Of(null, ("taurus-demon", 2));
        Lose(judge, "taurus-demon");
        Lose(judge, "capra-demon");
        Lose(judge, "capra-demon");
        judge.See(new Observation.FightStarted("taurus-demon"));
        Assert.Null(judge.Failure);
        judge.See(new Observation.FightLost("taurus-demon"));
        Assert.Contains("Taurus Demon", judge.Failure);
    }

    [Fact]
    public void After_the_run_fails_the_first_reason_stays_and_the_counting_goes_on()
    {
        var judge = Of(0, ("taurus-demon", 1));
        Lose(judge, "taurus-demon");
        var reason = judge.Failure;
        Assert.NotNull(reason);
        Lose(judge, "taurus-demon");
        judge.See(new Observation.Died(1, 1, false));
        Assert.Equal((reason, 2, 1), (judge.Failure, judge.AttemptsAgainst("taurus-demon"), judge.Deaths));
    }

    [Fact]
    public void Fleeing_as_the_game_means_it_gives_the_attempt_back()
    {
        var judge = Of(null, ("asylum-demon", 1));
        judge.See(new Observation.FightStarted("asylum-demon"));
        judge.See(new Observation.FightEscaped("asylum-demon"));
        Assert.Equal((null, 0), (judge.Failure, judge.AttemptsAgainst("asylum-demon")));
        Lose(judge, "asylum-demon");
        Assert.NotNull(judge.Failure);
    }

    [Fact]
    public void Winning_the_last_attempt_is_fine()
    {
        var judge = Of(null, ("taurus-demon", 1));
        judge.See(new Observation.FightStarted("taurus-demon"));
        judge.See(new Observation.BossDefeated("taurus-demon"));
        Assert.Null(judge.Failure);
    }

    [Fact]
    public void The_deaths_allowed_are_allowed_and_the_next_one_fails()
    {
        var judge = Of(2);
        judge.See(new Observation.Died(41, 1, false));
        judge.See(new Observation.Died(42, 1, false));
        Assert.Null(judge.Failure);
        judge.See(new Observation.Died(43, 1, false));
        Assert.NotNull(judge.Failure);
    }

    [Fact]
    public void No_deaths_allowed_means_the_first_one_fails_but_not_a_scripted_one()
    {
        var judge = Of(0);
        judge.See(new Observation.Died(1, 1, true));
        Assert.Null(judge.Failure);
        judge.See(new Observation.Died(2, 1, false));
        Assert.NotNull(judge.Failure);
    }

    [Fact]
    public void Without_limits_nothing_fails()
    {
        var judge = new Judge(Limits.None);
        for (var i = 0; i < 100; i++)
        {
            Lose(judge, "taurus-demon");
            judge.See(new Observation.Died(i, 1, false));
        }

        Assert.Null(judge.Failure);
    }
}
