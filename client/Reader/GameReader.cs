using System.Buffers.Binary;

namespace DarkSouls.Reader;

/// <summary>
/// Reads the state of DARK SOULS: REMASTERED. The signatures and most offsets come from DSAP (https://github.com/tathxo/DSAP, MIT,
/// Copyright (c) 2024 ArsonAssassin; notice in data/licenses/DSAP-MIT.txt).
/// </summary>
public sealed class GameReader
{
    private static readonly Signature GameDataSignature = new("48 8B 05 ?? ?? ?? ?? 45 33 ED 48 8B F1 48 85 C0");
    private static readonly Signature WorldSignature = new("48 8B 05 ?? ?? ?? ?? 48 8B 88 98 0B 00 00 8B 41 3C C3");
    private static readonly Signature FlagsSignature = new("48 8B 0D ?? ?? ?? ?? 99 33 C2 45 33 C0 2B C2 8D 50 F6");
    private static readonly Signature SessionSignature = new("48 8B 05 ?? ?? ?? ?? 0F 28 01 66 0F 7F 80 ?? ?? 00 00 C6 80");

    private const ulong PlayerAt = 0x10;
    private const ulong HealthAt = 0x14;
    private const ulong DeathsAt = 0x98;
    private const ulong PlayTimeAt = 0xA4;
    private const ulong MapAt = 0xA22;
    private const ulong OnlineAt = 0xB7D;

    private readonly IMemory memory;
    private readonly ulong gameData;
    private readonly ulong world;
    private readonly ulong flags;
    private readonly ulong session;

    private GameReader(IMemory memory, ulong gameData, ulong world, ulong flags, ulong session)
    {
        this.memory = memory;
        this.gameData = gameData;
        this.world = world;
        this.flags = flags;
        this.session = session;
    }

    /// <summary>Finds what it needs in the game, or says what it could not find: another version, or a game still starting.</summary>
    public static (GameReader? Reader, IReadOnlyList<string> Missing) Attach(IMemory memory)
    {
        var image = Signature.ReadImage(memory);
        var missing = new List<string>();
        ulong Find(string name, Signature signature)
        {
            var found = signature.FindGlobal(memory, image);
            if (found == null) missing.Add(name);
            return found ?? 0;
        }

        var reader = new GameReader(
            memory,
            Find("game data", GameDataSignature),
            Find("world", WorldSignature),
            Find("event flags", FlagsSignature),
            Find("session", SessionSignature));
        return missing.Count > 0 ? (null, missing) : (reader, missing);
    }

    /// <summary>
    /// The two places the online mark may be. DSAP reads it beside the pointer, not through it, although it reads its neighbours both
    /// ways; until a test in the game says which is right, any of them on counts as online.
    /// </summary>
    public (byte? Beside, byte? Through) OnlineMarks()
    {
        var through = memory.ReadPointer(session);
        return (memory.ReadByte(session + OnlineAt), through == null ? null : memory.ReadByte(through.Value + OnlineAt));
    }

    /// <summary>The game now, or null when no character is loaded or anything could not be read.</summary>
    public Frame? Read()
    {
        var data = memory.ReadPointer(gameData);
        if (data == null || memory.ReadInt(data.Value + PlayTimeAt) is null or 0) return null;
        var deaths = memory.ReadInt(data.Value + DeathsAt);
        var player = memory.ReadPointer(data.Value + PlayerAt);
        var health = player == null ? null : memory.ReadInt(player.Value + HealthAt);
        var flagsNow = ReadFlags();
        var place = memory.ReadPointer(world);
        // The map's two numbers, then 4 bytes to skip and the position.
        Span<byte> where = stackalloc byte[18];
        if (deaths == null || health == null || flagsNow == null || place == null || !memory.TryRead(place.Value + MapAt, where)) return null;
        // The game may have been left while this was read.
        if (memory.ReadInt(data.Value + PlayTimeAt) is null or 0) return null;
        return new Frame(
            deaths.Value,
            health.Value,
            new MapId(where[1], where[0]),
            BinaryPrimitives.ReadSingleLittleEndian(where[6..]),
            BinaryPrimitives.ReadSingleLittleEndian(where[10..]),
            BinaryPrimitives.ReadSingleLittleEndian(where[14..]),
            flagsNow);
    }

    private byte[]? ReadFlags()
    {
        var manager = memory.ReadPointer(flags);
        var start = manager == null ? null : memory.ReadPointer(manager.Value);
        var all = new byte[EventFlags.Size];
        return start != null && memory.TryRead(start.Value, all) ? all : null;
    }
}
