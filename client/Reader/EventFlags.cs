namespace DarkSouls.Reader;

/// <summary>Where the game keeps an event flag: a group, a map and a number, packed as bits from the highest down.</summary>
public static class EventFlags
{
    /// <summary>The size of all of them: group 0, which has one map, and four groups of 18.</summary>
    public const int Size = MapSize * (1 + 4 * 18);

    private const int MapSize = 0x500;
    private const int ThousandSize = 128;
    private const string Groups = "1567";

    private static readonly string[] Maps =
    [
        "000", "100", "101", "102", "110", "120", "121", "130", "131", "132", "140", "141", "150", "151", "160", "170", "180", "181",
    ];

    public static (int Offset, uint Mask) Locate(int flag)
    {
        var id = flag.ToString("D8");
        var map = Array.IndexOf(Maps, id.Substring(1, 3));
        var group = id[0] == '0' && map == 0 ? 0 : 1 + Groups.IndexOf(id[0]) * Maps.Length + map;
        if (map < 0 || (id[0] != '0' && !Groups.Contains(id[0])) || (id[0] == '0' && map != 0))
        {
            throw new ArgumentOutOfRangeException(nameof(flag), flag, "unknown event flag");
        }

        var number = int.Parse(id[5..]);
        return (group * MapSize + (id[4] - '0') * ThousandSize + number / 32 * 4, 0x80000000u >> (number % 32));
    }

    public static bool IsOn(byte[] flags, int flag)
    {
        var (offset, mask) = Locate(flag);
        return (BitConverter.ToUInt32(flags, offset) & mask) != 0;
    }

    public static void Set(byte[] flags, int flag, bool on)
    {
        var (offset, mask) = Locate(flag);
        var word = BitConverter.ToUInt32(flags, offset);
        BitConverter.TryWriteBytes(flags.AsSpan(offset), on ? word | mask : word & ~mask);
    }

    /// <summary>The flags that are not the same in both, and whether the second has them on.</summary>
    public static IEnumerable<(int Flag, bool On)> Differences(byte[] before, byte[] after)
    {
        for (var offset = 0; offset < Size; offset += 4)
        {
            var now = BitConverter.ToUInt32(after, offset);
            var changed = BitConverter.ToUInt32(before, offset) ^ now;
            for (var bit = 0; changed != 0; bit++, changed <<= 1)
            {
                // A thousand has room for 1024: the last ones are no flags.
                if ((changed & 0x80000000u) == 0 || offset % ThousandSize * 8 + bit > 999) continue;
                yield return (FlagAt(offset, bit), (now & (0x80000000u >> bit)) != 0);
            }
        }
    }

    private static int FlagAt(int offset, int bit)
    {
        var block = offset / MapSize;
        var number = offset % MapSize / ThousandSize * 1000 + offset % ThousandSize * 8 + bit;
        if (block == 0) return number;
        var group = Groups[(block - 1) / Maps.Length] - '0';
        return group * 10_000_000 + int.Parse(Maps[(block - 1) % Maps.Length]) * 10_000 + number;
    }
}
