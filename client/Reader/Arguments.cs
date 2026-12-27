namespace DarkSouls.Reader;

/// <summary>What the program was asked to do.</summary>
/// <param name="Code">the challenge of a new run, or null for none</param>
/// <param name="Resume">the run to go on with</param>
public sealed record Arguments(string? Record, string? Replay, int? Simulate, string? Code, Guid? Resume, string? Runs, Uri? Server, Limits Limits)
{
    /// <summary>The public site, for whoever only opens the program and pastes a code.</summary>
    public static readonly Uri PublicServer = new("wss://darksouls-challenge.renanabade.workers.dev");

    public const string Usage = """
        darksouls-reader            asks for a challenge code, and sends the run to the public site
        darksouls-reader [--record <file> | --replay <file> | --simulate <seed>] [--deaths <n>] [--attempts <boss>=<n>]...
                         [--code <code> | --resume <run>] [--runs <folder>] [--server <url>]

        --record    also writes what is seen to a new file, to be replayed without the game
        --replay    reads such a file instead of the game
        --simulate  plays a made-up game instead, the same for the same number
        --deaths    says when the run has more deaths than this, whatever the challenge says
        --attempts  says when this many fights against a boss were lost; the boss by its id, as in data/ds1/bosses.json
        --code      keeps what happens as a run of this challenge
        --resume    goes on with a run, by its id
        --runs      the folder that keeps them, instead of the usual one
        --server    reads the challenge's limits there, and sends the run as it happens: ws://localhost:8080
        """;

    /// <exception cref="FormatException">when they make no sense</exception>
    public static Arguments Parse(string[] args)
    {
        string? record = null, replay = null, code = null, runs = null;
        int? deaths = null, simulate = null;
        Guid? resume = null;
        Uri? server = null;
        var attempts = new Dictionary<string, int>();
        for (var i = 0; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length) throw new FormatException($"{args[i]} needs a value");
            var value = args[i + 1];
            switch (args[i])
            {
                case "--record":
                    record = value;
                    break;
                case "--replay":
                    replay = value;
                    break;
                case "--simulate":
                    simulate = Number(value, 0);
                    break;
                case "--code":
                    code = value;
                    break;
                case "--runs":
                    runs = value;
                    break;
                case "--resume":
                    resume = Guid.TryParse(value, out var run) ? run : throw new FormatException($"not a run's id: {value}");
                    break;
                case "--server":
                    server = Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "ws" or "wss" ? uri : throw new FormatException($"not a ws:// or wss:// address: {value}");
                    break;
                case "--deaths":
                    deaths = Number(value, 0);
                    break;
                case "--attempts":
                    var parts = value.Split('=');
                    if (parts.Length != 2 || !GameData.Fights.ContainsKey(parts[0])) throw new FormatException($"not <boss>=<n>, or no such boss: {value}");
                    attempts[parts[0]] = Number(parts[1], 1);
                    break;
                default:
                    throw new FormatException($"unknown option: {args[i]}");
            }
        }

        if (new object?[] { record, replay, simulate }.Count(o => o != null) > 1) throw new FormatException("--record, --replay and --simulate do not go together");
        if (code != null && resume != null) throw new FormatException("--code and --resume do not go together");
        if (server != null && code == null && resume == null) throw new FormatException("--server needs a run: --code or --resume");
        return new Arguments(record, replay, simulate, code, resume, runs, server, new Limits(deaths, attempts));
    }

    private static int Number(string text, int least) =>
        int.TryParse(text, out var number) && number >= least ? number : throw new FormatException($"not a number from {least} up: {text}");
}
