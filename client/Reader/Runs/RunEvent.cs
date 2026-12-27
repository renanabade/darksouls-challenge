using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace DarkSouls.Reader.Runs;

/// <summary>Something that happened in a run, as contract/run describes it.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Started), "started")]
[JsonDerivedType(typeof(Death), "death")]
[JsonDerivedType(typeof(MapEntered), "map-entered")]
[JsonDerivedType(typeof(FightStarted), "fight-started")]
[JsonDerivedType(typeof(FightLost), "fight-lost")]
[JsonDerivedType(typeof(FightEscaped), "fight-escaped")]
[JsonDerivedType(typeof(BossDefeated), "boss-defeated")]
[JsonDerivedType(typeof(RuleBroken), "rule-broken")]
[JsonDerivedType(typeof(Ended), "ended")]
public abstract record RunEvent(int Number, DateTime At)
{
    public enum Modes { Enforce, Observe }

    public enum Sources { Game, Simulator }

    public enum Outcomes { Finished, Failed, Abandoned }

    public sealed record Started(int Number, DateTime At, string Code, Modes Mode, Sources Source) : RunEvent(Number, At);

    /// <param name="Deaths">the run's total, this one included</param>
    public sealed record Death(int Number, DateTime At, int Deaths) : RunEvent(Number, At);

    public sealed record MapEntered(int Number, DateTime At, string Map) : RunEvent(Number, At);

    public sealed record FightStarted(int Number, DateTime At, string Boss) : RunEvent(Number, At);

    public sealed record FightLost(int Number, DateTime At, string Boss) : RunEvent(Number, At);

    public sealed record FightEscaped(int Number, DateTime At, string Boss) : RunEvent(Number, At);

    public sealed record BossDefeated(int Number, DateTime At, string Boss) : RunEvent(Number, At);

    public sealed record RuleBroken(int Number, DateTime At, int Rule) : RunEvent(Number, At);

    public sealed record Ended(int Number, DateTime At, Outcomes Outcome) : RunEvent(Number, At);

    internal string? Problem() => this switch
    {
        _ when Number < 1 => "the number must be at least 1",
        Started when Number != 1 => "\"started\" must be event 1",
        not Started when Number == 1 => "event 1 must be \"started\"",
        Death { Deaths: < 1 } => "\"deaths\" must be at least 1",
        MapEntered { Map: var map } when !Regex.IsMatch(map, "^m[0-9]{2}_[0-9]{2}$") => "\"map\" must look like m10_01",
        RuleBroken { Rule: < 1 } => "\"rule\" must be at least 1",
        _ => null,
    };
}

/// <summary>What the client and the server say to each other about a run.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Hello), "hello")]
[JsonDerivedType(typeof(Events), "events")]
[JsonDerivedType(typeof(Received), "received")]
[JsonDerivedType(typeof(Refused), "refused")]
public abstract record RunMessage
{
    public const int Version = 1;
    public const int MaxEvents = 100;

    public sealed record Hello(int Contract, Guid Run, string Key) : RunMessage;

    public sealed record Events([property: JsonPropertyName("events")] IReadOnlyList<RunEvent> Items) : RunMessage;

    public sealed record Received(int Through) : RunMessage;

    public sealed record Refused(string Reason) : RunMessage;

    internal string? Problem() => this switch
    {
        Hello { Contract: < 1 } => "\"contract\" must be at least 1",
        Hello { Key.Length: < 32 or > 128 } => "\"key\" must have 32 to 128 characters",
        Events { Items.Count: < 1 or > MaxEvents } => $"a message has 1 to {MaxEvents} events",
        Events { Items: var items } => items.Select(i => i.Problem()).FirstOrDefault(p => p != null)
            ?? (items.Zip(items.Skip(1)).All(pair => pair.Second.Number == pair.First.Number + 1) ? null : "the events are not in a row"),
        Received { Through: < 0 } => "\"through\" must be at least 0",
        _ => null,
    };
}

/// <summary>Run messages as JSON: strict on what the contract names, and deaf to fields it does not.</summary>
public static class RunJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowOutOfOrderMetadataProperties = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) },
    };

    public static string Write(RunMessage message) => JsonSerializer.Serialize(message, Options);

    public static string Write(RunEvent happened) => JsonSerializer.Serialize(happened, Options);

    /// <exception cref="JsonException">when it does not follow the contract</exception>
    public static RunMessage Read(string json) => Checked(Parse<RunMessage>(json), m => m.Problem());

    /// <exception cref="JsonException">when it does not follow the contract</exception>
    public static RunEvent ReadEvent(string json) => Checked(Parse<RunEvent>(json), e => e.Problem());

    private static T Parse<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException("this is null");
        }
        catch (NotSupportedException noType)
        {
            throw new JsonException("this has no type", noType);
        }
    }

    private static T Checked<T>(T value, Func<T, string?> problem) => problem(value) is { } text ? throw new JsonException(text) : value;
}
