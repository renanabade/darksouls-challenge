using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DarkSouls.Reader;

/// <summary>The memory of a running process, opened with the right to read it and no other.</summary>
public sealed partial class ProcessMemory : IMemory, IDisposable
{
    private const uint VmRead = 0x0010;
    private const uint QueryLimitedInformation = 0x1000;

    private readonly SafeProcessHandle handle;

    private ProcessMemory(SafeProcessHandle handle, ulong start, int size)
    {
        this.handle = handle;
        ModuleStart = start;
        ModuleSize = size;
    }

    public ulong ModuleStart { get; }

    public int ModuleSize { get; }

    public static ProcessMemory Open(Process process)
    {
        var module = process.MainModule ?? throw new InvalidOperationException("the game has no main module yet");
        var handle = OpenProcess(VmRead | QueryLimitedInformation, false, process.Id);
        if (handle.IsInvalid) throw new System.ComponentModel.Win32Exception();
        return new ProcessMemory(handle, (ulong)module.BaseAddress, module.ModuleMemorySize);
    }

    public unsafe bool TryRead(ulong address, Span<byte> buffer)
    {
        fixed (byte* target = buffer)
        {
            return ReadProcessMemory(handle, (nint)address, target, (nuint)buffer.Length, out var read) && read == (nuint)buffer.Length;
        }
    }

    public void Dispose() => handle.Dispose();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool ReadProcessMemory(SafeProcessHandle process, nint address, byte* buffer, nuint size, out nuint read);
}
