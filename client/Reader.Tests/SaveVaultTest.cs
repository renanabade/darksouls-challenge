namespace DarkSouls.Reader.Tests;

/// <summary>Only ever on made-up files in a folder of its own.</summary>
public sealed class SaveVaultTest : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("save-vault-test-").FullName;
    private readonly Guid run = Guid.NewGuid();
    private bool gameIsRunning;

    private string Save => Path.Combine(folder, "game.sl2");

    private string Vault => Path.Combine(folder, "vault");

    public void Dispose() => Directory.Delete(folder, true);

    private SaveVault Open() => new(Save, Vault, () => gameIsRunning);

    private string Clean()
    {
        var clean = Path.Combine(folder, "new.sl2");
        File.WriteAllText(clean, "clean");
        return clean;
    }

    private string[] Archived() =>
        Directory.GetFiles(Path.Combine(Vault, "runs", run.ToString())).Order().Select(File.ReadAllText).ToArray();

    [Fact]
    public void A_run_restarts_from_the_clean_save_and_the_players_own_comes_back()
    {
        File.WriteAllText(Save, "mine");
        Open().Begin(run, Clean());
        Assert.Equal("clean", File.ReadAllText(Save));
        File.WriteAllText(Save, "first try");
        Open().Restart();
        Assert.Equal("clean", File.ReadAllText(Save));
        File.WriteAllText(Save, "second try");
        Open().End();
        Assert.Equal("mine", File.ReadAllText(Save));
        Assert.Equal(["first try", "second try"], Archived());
        Assert.Null(Open().Run);
    }

    [Fact]
    public void Without_a_clean_save_the_game_makes_its_own()
    {
        File.WriteAllText(Save, "mine");
        Open().Begin(run);
        Assert.False(File.Exists(Save));
        Open().End();
        Assert.Equal("mine", File.ReadAllText(Save));
    }

    [Fact]
    public void A_player_without_a_save_ends_without_one()
    {
        Open().Begin(run);
        File.WriteAllText(Save, "first try");
        Open().End();
        Assert.False(File.Exists(Save));
        Assert.Equal(["first try"], Archived());
    }

    [Fact]
    public void Nothing_is_touched_while_the_game_runs()
    {
        File.WriteAllText(Save, "mine");
        gameIsRunning = true;
        Assert.Throws<InvalidOperationException>(() => Open().Begin(run));
        gameIsRunning = false;
        Open().Begin(run, Clean());
        gameIsRunning = true;
        Assert.Throws<InvalidOperationException>(() => Open().Restart());
        Assert.Throws<InvalidOperationException>(() => Open().End());
        Assert.Equal("clean", File.ReadAllText(Save));
    }

    [Fact]
    public void A_second_run_cannot_take_the_save_of_the_first()
    {
        File.WriteAllText(Save, "mine");
        Open().Begin(run, Clean());
        Assert.Throws<InvalidOperationException>(() => Open().Begin(Guid.NewGuid()));
        Open().End();
        Assert.Equal("mine", File.ReadAllText(Save));
    }

    [Fact]
    public void A_players_save_that_changed_in_the_vault_is_not_put_back()
    {
        File.WriteAllText(Save, "mine");
        Open().Begin(run, Clean());
        File.WriteAllText(Directory.GetFiles(Vault, "player-*").Single(), "broken");
        Assert.Throws<InvalidOperationException>(() => Open().End());
        Assert.Equal("clean", File.ReadAllText(Save));
        Assert.Equal(run, Open().Run);
    }

    [Fact]
    public void Ending_again_after_a_crash_before_the_end_was_noted_keeps_the_players_save()
    {
        File.WriteAllText(Save, "mine");
        Open().Begin(run, Clean());
        var state = File.ReadAllText(Path.Combine(Vault, "state.json"));
        Open().End();
        File.WriteAllText(Path.Combine(Vault, "state.json"), state);
        Open().End();
        Assert.Equal("mine", File.ReadAllText(Save));
    }
}
