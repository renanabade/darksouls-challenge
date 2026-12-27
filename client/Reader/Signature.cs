using System.Buffers.Binary;
using System.Globalization;

namespace DarkSouls.Reader;

/// <summary>
/// An instruction of the game that names a global by its distance from itself. Finding the instruction finds the global, wherever the
/// game was loaded. "??" is a byte that may be anything.
/// </summary>
public sealed class Signature
{
    private const int PageSize = 0x1000;

    /// <summary>Every one here begins with a 3-byte opcode, then the 4 bytes of the distance.</summary>
    private const int DistanceAt = 3;

    private readonly int[] pattern;

    public Signature(string pattern)
    {
        this.pattern = pattern.Split(' ').Select(b => b == "??" ? -1 : int.Parse(b, NumberStyles.HexNumber)).ToArray();
    }

    /// <summary>The address of the global, or null when the instruction is not there. The first one found counts, as in DSAP.</summary>
    public ulong? FindGlobal(IMemory memory, byte[] image)
    {
        var at = IndexIn(image);
        if (at < 0) return null;
        var distance = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(at + DistanceAt));
        return (ulong)((long)memory.ModuleStart + at + DistanceAt + 4 + distance);
    }

    private int IndexIn(byte[] image)
    {
        for (var at = 0; at <= image.Length - pattern.Length; at++)
        {
            var i = 0;
            while (i < pattern.Length && (pattern[i] < 0 || pattern[i] == image[at + i])) i++;
            if (i == pattern.Length) return at;
        }

        return -1;
    }

    /// <summary>The game's module as it is in memory. Pages that cannot be read are left as zeros.</summary>
    public static byte[] ReadImage(IMemory memory)
    {
        var image = new byte[memory.ModuleSize];
        for (var at = 0; at < image.Length; at += PageSize)
        {
            memory.TryRead(memory.ModuleStart + (ulong)at, image.AsSpan(at, Math.Min(PageSize, image.Length - at)));
        }

        return image;
    }
}
