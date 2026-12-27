using System.Security.Cryptography;
using System.Text.Json;

namespace DarkSouls.Reader;

/// <summary>
/// Keeps the player's save apart while a run is played on another, and gives it back. The game holds every character in one file, so a
/// run never touches the player's own: it is copied, checked, and only then replaced. Nothing is ever thrown away: the save of a failed
/// run goes to an archive. A crash at any point leaves the player's save in the vault, and <see cref="End"/> brings it back.
/// </summary>
public sealed class SaveVault(string saveFile, string folder, Func<bool> gameIsRunning)
{
    private sealed record State(Guid Run, string? Kept, string? KeptHash);

    private string StateFile => Path.Combine(folder, "state.json");

    private string CleanFile => Path.Combine(folder, "clean.sl2");

    public Guid? Run => ReadState()?.Run;

    /// <summary>Puts the player's save away and a clean one in its place, or none, so the game makes a new one.</summary>
    public void Begin(Guid run, string? cleanSave = null)
    {
        RefuseWhileRunning();
        if (ReadState() != null) throw new InvalidOperationException("another run still holds the save: end it first");
        Directory.CreateDirectory(folder);
        string? kept = null, hash = null;
        if (File.Exists(saveFile))
        {
            kept = $"player-{run}.sl2";
            hash = CopyChecked(saveFile, Path.Combine(folder, kept));
        }

        if (cleanSave == null) File.Delete(CleanFile);
        else CopyChecked(cleanSave, CleanFile);
        WriteState(new State(run, kept, hash));
        PutClean();
    }

    /// <summary>Archives the run's save and starts it again from the clean one.</summary>
    public void Restart()
    {
        RefuseWhileRunning();
        Archive(Current());
        PutClean();
    }

    /// <summary>Archives the run's save and gives the player's back.</summary>
    public void End()
    {
        RefuseWhileRunning();
        var state = Current();
        var kept = state.Kept == null ? null : Path.Combine(folder, state.Kept);
        if (kept != null && (!File.Exists(kept) || HashOf(kept) != state.KeptHash))
        {
            throw new InvalidOperationException($"the player's save in the vault is missing or not as it was put there: {kept}");
        }

        Archive(state);
        if (kept == null) File.Delete(saveFile);
        else CopyChecked(kept, saveFile);
        File.Delete(StateFile);
    }

    private void PutClean()
    {
        if (File.Exists(CleanFile)) CopyChecked(CleanFile, saveFile);
        else File.Delete(saveFile);
    }

    private void Archive(State state)
    {
        if (!File.Exists(saveFile)) return;
        var archive = Path.Combine(folder, "runs", state.Run.ToString());
        Directory.CreateDirectory(archive);
        CopyChecked(saveFile, Path.Combine(archive, $"{Directory.GetFiles(archive).Length + 1}.sl2"));
    }

    private void RefuseWhileRunning()
    {
        if (gameIsRunning()) throw new InvalidOperationException("close the game first: it would write over the save");
    }

    private State Current() => ReadState() ?? throw new InvalidOperationException("no run holds the save");

    private State? ReadState() => File.Exists(StateFile) ? JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile)) : null;

    private void WriteState(State state)
    {
        var next = StateFile + ".new";
        File.WriteAllText(next, JsonSerializer.Serialize(state));
        File.Move(next, StateFile, true);
    }

    /// <summary>Copies beside the target, checks the copy, and only then puts it in place. Returns its hash.</summary>
    private static string CopyChecked(string from, string to)
    {
        var next = to + ".new";
        File.Copy(from, next, true);
        var hash = HashOf(from);
        if (HashOf(next) != hash) throw new IOException($"the copy of {from} came out different");
        File.Move(next, to, true);
        return hash;
    }

    private static string HashOf(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
