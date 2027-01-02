using System.Runtime.InteropServices;

namespace Odinson.Tests.Reading;

// A few pages, and one behind them that can't be read.
internal sealed unsafe class EndedMemory : IDisposable
{
    private const int ReadAndWrite = 3, Nothing = 0, PrivateOnLinux = 0x22, PrivateOnMac = 0x1002;

    private readonly int _room = Environment.SystemPageSize;
    private readonly byte* _start;

    public EndedMemory()
    {
        _start = Map(null, 2 * _room, ReadAndWrite, OperatingSystem.IsMacOS() ? PrivateOnMac : PrivateOnLinux, -1, 0);
        Assert.NotEqual(-1, (nint)_start);
        Assert.Equal(0, Protect(_start + _room, _room, Nothing));
    }

    public Span<byte> Last(int length) => new(_start + _room - length, length);

    public void Dispose() => _ = Unmap(_start, 2 * _room);

    [DllImport("libc", EntryPoint = "mmap")]
    private static extern byte* Map(void* address, nint length, int access, int kind, int file, nint offset);

    [DllImport("libc", EntryPoint = "mprotect")]
    private static extern int Protect(void* address, nint length, int access);

    [DllImport("libc", EntryPoint = "munmap")]
    private static extern int Unmap(void* address, nint length);
}
