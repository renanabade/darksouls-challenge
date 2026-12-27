using System.Text.Json;
using System.Text.Json.Nodes;
using DarkSouls.Reader.Runs;

namespace DarkSouls.Reader.Tests;

/// <summary>The C# side of contract/run, against the examples every language is tested with.</summary>
public class RunContractTest
{
    private static readonly JsonNode Examples = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "examples.json")))!;

    public static TheoryData<string, string> Valid() => Group("valid");

    public static TheoryData<string, string> Invalid() => Group("invalid");

    private static TheoryData<string, string> Group(string name)
    {
        var data = new TheoryData<string, string>();
        foreach (var example in Examples[name]!.AsArray()) data.Add((string)example!["name"]!, example["message"]!.ToJsonString());
        return data;
    }

    [Theory]
    [MemberData(nameof(Valid))]
    public void Reads_valid_messages_and_writes_them_back(string name, string message)
    {
        var written = JsonNode.Parse(RunJson.Write(RunJson.Read(message)));
        Assert.True(JsonNode.DeepEquals(Plain(JsonNode.Parse(message)!), Plain(written!)), $"{name}: {written}");
    }

    [Theory]
    [MemberData(nameof(Invalid))]
    public void Refuses_invalid_messages(string name, string message) =>
        Assert.True(Record.Exception(() => RunJson.Read(message)) is JsonException, name);

    /// <summary>"30.250Z" and "30.25Z" are the same moment.</summary>
    private static JsonNode Plain(JsonNode message)
    {
        foreach (var item in message["events"]?.AsArray() ?? []) item!["at"] = DateTime.Parse((string)item["at"]!).ToUniversalTime().Ticks;
        return message;
    }
}
