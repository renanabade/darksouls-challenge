using System.Buffers.Binary;

namespace DarkSouls.Reader;

/// <summary>The game's memory, to read. There is no way to write, on purpose.</summary>
public interface IMemory
{
    ulong ModuleStart { get; }

    int ModuleSize { get; }

    /// <summary>Fills the buffer, or returns false: the address is not there, now or any more.</summary>
    bool TryRead(ulong address, Span<byte> buffer);
}

public static class MemoryExtensions
{
    public static ulong? ReadPointer(this IMemory memory, ulong address)
    {
        Span<byte> bytes = stackalloc byte[8];
        if (!memory.TryRead(address, bytes)) return null;
        var pointer = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        return pointer == 0 ? null : pointer;
    }

    public static int? ReadInt(this IMemory memory, ulong address)
    {
        Span<byte> bytes = stackalloc byte[4];
        return memory.TryRead(address, bytes) ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : null;
    }

    public static byte? ReadByte(this IMemory memory, ulong address)
    {
        Span<byte> bytes = stackalloc byte[1];
        return memory.TryRead(address, bytes) ? bytes[0] : null;
    }
}
