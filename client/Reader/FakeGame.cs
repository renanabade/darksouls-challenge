namespace DarkSouls.Reader;

/// <summary>
/// A made-up session, frame by frame, as the game would look to the reader: everything after the reading of memory runs as it would with
/// the game. The same seed always plays the same.
/// </summary>
public static class FakeGame
{
    private static readonly (string Boss, MapId Map)[] Journey =
    [
        ("asylum-demon", new(18, 1)), ("taurus-demon", new(10, 1)), ("bell-gargoyles", new(10, 1)), ("gaping-dragon", new(10, 0)),
        ("chaos-witch-quelaag", new(14, 0)), ("iron-golem", new(15, 0)), ("ornstein-and-smough", new(15, 1)), ("gwyn-lord-of-cinder", new(18, 0)),
    ];

    public static IEnumerable<Frame?> Play(int seed)
    {
        var random = new Random(seed);
        var flags = new byte[EventFlags.Size];
        var deaths = 0;
        var map = Journey[0].Map;

        Frame At(int health = 500) => new(deaths, health, map, 0, 0, 0, (byte[])flags.Clone());
        IEnumerable<Frame?> For(int looks, Func<Frame?> frame) => Enumerable.Range(0, looks).Select(_ => frame());

        foreach (var (boss, place) in Journey)
        {
            var fight = GameData.Fights[boss];
            for (var tries = random.Next(1, 4); tries > 0; tries--)
            {
                foreach (var frame in For(10, () => null)) yield return frame;
                map = place;
                foreach (var frame in For(random.Next(30, 60), () => At())) yield return frame;
                EventFlags.Set(flags, fight, true);
                foreach (var frame in For(random.Next(30, 60), () => At())) yield return frame;
                if (tries == 1)
                {
                    EventFlags.Set(flags, GameData.Bosses.Single(b => b.Id == boss).Flag, true);
                    foreach (var frame in For(30, () => At())) yield return frame;
                    break;
                }

                foreach (var frame in For(5, () => At(0))) yield return frame;
                deaths++;
                foreach (var frame in For(10, () => At(0))) yield return frame;
                EventFlags.Set(flags, fight, false);
            }
        }
    }
}
