using System.Buffers.Binary;

namespace DarkSouls.Reader.Tests;

public class GameReaderTest
{
    private const ulong Start = 0x140000000;
    private const ulong Heap = 0x200000000;

    /// <summary>A module with the four instructions in it, and a heap where they lead.</summary>
    private sealed class FakeMemory : IMemory
    {
        public readonly byte[] Module = new byte[0x4000];
        public readonly byte[] Data = new byte[0x20000];

        public ulong ModuleStart => Start;

        public int ModuleSize => Module.Length;

        public bool TryRead(ulong address, Span<byte> buffer)
        {
            var (bytes, from) = address >= Heap ? (Data, address - Heap) : (Module, address - Start);
            if (address < Start || from + (ulong)buffer.Length > (ulong)bytes.Length) return false;
            bytes.AsSpan((int)from, buffer.Length).CopyTo(buffer);
            return true;
        }

        public void Instruction(int at, string hex, int global)
        {
            Convert.FromHexString(hex.Replace(" ", "")).CopyTo(Module, at);
            BinaryPrimitives.WriteInt32LittleEndian(Module.AsSpan(at + 3), global - (at + 7));
        }

        public void Global(int at, ulong value) => BinaryPrimitives.WriteUInt64LittleEndian(Module.AsSpan(at), value);

        public void Pointer(int at, ulong value) => BinaryPrimitives.WriteUInt64LittleEndian(Data.AsSpan(at), value);

        public void Int(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(Data.AsSpan(at), value);
    }

    private static FakeMemory Game()
    {
        var memory = new FakeMemory();
        memory.Instruction(0x0FF8, "48 8B 05 00 00 00 00 45 33 ED 48 8B F1 48 85 C0", 0x3000); // across two pages
        memory.Instruction(0x1200, "48 8B 05 00 00 00 00 48 8B 88 98 0B 00 00 8B 41 3C C3", 0x3008);
        memory.Instruction(0x1300, "48 8B 0D 00 00 00 00 99 33 C2 45 33 C0 2B C2 8D 50 F6", 0x3010);
        memory.Instruction(0x1400, "48 8B 05 00 00 00 00 0F 28 01 66 0F 7F 80 40 0B 00 00 C6 80", 0x3018);
        memory.Global(0x3000, Heap);
        memory.Global(0x3008, Heap + 0x1000);
        memory.Global(0x3010, Heap + 0x2000);
        memory.Global(0x3018, Heap + 0x3000);
        memory.Pointer(0x10, Heap + 0x100); // the player
        memory.Int(0x114, 432);
        memory.Int(0x98, 17);
        memory.Int(0xA4, 90_000);
        memory.Data[0x1A22] = 2;
        memory.Data[0x1A23] = 10;
        BinaryPrimitives.WriteSingleLittleEndian(memory.Data.AsSpan(0x1A28), 1.5f);
        BinaryPrimitives.WriteSingleLittleEndian(memory.Data.AsSpan(0x1A2C), -2f);
        BinaryPrimitives.WriteSingleLittleEndian(memory.Data.AsSpan(0x1A30), 300f);
        memory.Pointer(0x2000, Heap + 0x4000); // the flags
        return memory;
    }

    [Fact]
    public void Reads_a_loaded_character()
    {
        var memory = Game();
        var (offset, mask) = EventFlags.Locate(3);
        BinaryPrimitives.WriteUInt32LittleEndian(memory.Data.AsSpan(0x4000 + offset), mask);
        var state = GameReader.Attach(memory).Reader!.Read()!;
        Assert.Equal(17, state.Deaths);
        Assert.Equal(432, state.Health);
        Assert.Equal(new MapId(10, 2), state.Map);
        Assert.Equal(["bell-gargoyles"], Snapshot.Of(state).Defeated);
        Assert.Equal((1.5f, -2f, 300f), (state.X, state.Y, state.Z));
    }

    [Fact]
    public void Reads_nothing_in_the_menu()
    {
        var memory = Game();
        memory.Int(0xA4, 0);
        Assert.Null(GameReader.Attach(memory).Reader!.Read());
    }

    [Fact]
    public void Reads_nothing_through_a_pointer_that_leads_nowhere()
    {
        var memory = Game();
        memory.Pointer(0x10, 0x7000000000);
        Assert.Null(GameReader.Attach(memory).Reader!.Read());
    }

    [Fact]
    public void Says_what_it_did_not_find()
    {
        var memory = Game();
        memory.Module.AsSpan(0x1200, 18).Clear();
        var (reader, missing) = GameReader.Attach(memory);
        Assert.Null(reader);
        Assert.Equal(["world"], missing);
    }

    [Theory]
    [InlineData(2, 0x0, 0x20000000u)]
    [InlineData(16, 0x0, 0x00008000u)]
    [InlineData(11010901, 0xF70, 0x04000000u)]
    [InlineData(11210000, 0x2300, 0x80000000u)]
    [InlineData(11810900, 0x5A70, 0x08000000u)]
    public void Finds_a_flag(int flag, int offset, uint mask) => Assert.Equal((offset, mask), EventFlags.Locate(flag));

    [Fact]
    public void Every_boss_has_a_flag_it_can_find()
    {
        Assert.Equal(26, GameData.Bosses.Count);
        Assert.Equal(26, GameData.Bosses.Select(b => EventFlags.Locate(b.Flag)).Distinct().Count());
    }

    [Fact]
    public void Every_boss_has_a_fight_of_its_own()
    {
        Assert.Equal(GameData.Bosses.Select(b => b.Id).Order(), GameData.Fights.Keys.Order());
        Assert.Equal(26, GameData.Fights.Values.Select(EventFlags.Locate).Distinct().Count());
    }

    [Fact]
    public void A_fight_mark_means_nothing_once_the_boss_is_defeated()
    {
        var flags = new byte[EventFlags.Size];
        EventFlags.Set(flags, GameData.Fights["taurus-demon"], true);
        var frame = new Frame(0, 1, new MapId(10, 1), 0, 0, 0, flags);
        Assert.Equal(["taurus-demon"], Snapshot.Of(frame).Fighting);
        EventFlags.Set(flags, GameData.Bosses.Single(b => b.Id == "taurus-demon").Flag, true);
        Assert.Empty(Snapshot.Of(frame).Fighting);
    }

    [Fact]
    public void A_map_names_the_areas_it_holds()
    {
        Assert.Equal(["undead-burg", "undead-parish"], GameData.AreasOf(new MapId(10, 1)).Select(a => a.Id));
        Assert.Equal(["firelink-shrine"], GameData.AreasOf(new MapId(10, 2)).Select(a => a.Id));
        Assert.Empty(GameData.AreasOf(new MapId(255, 255)));
    }
}
