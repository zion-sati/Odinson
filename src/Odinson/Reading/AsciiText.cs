using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Odinson.Reading;

// Turns bytes that are known to be ASCII into characters in one pass, sixteen at a time where there are as many.
internal static class AsciiText
{
    // The destination is as long as bytes.
    public static void Widen(ReadOnlySpan<byte> bytes, Span<char> destination)
    {
        int length = Math.Min(bytes.Length, destination.Length);
        ref byte source = ref MemoryMarshal.GetReference(bytes);
        ref ushort target = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(destination));
        if (length >= Vector128<byte>.Count)
        {
            // The last sixteen may overlap those before.
            int last = length - Vector128<byte>.Count;
            for (int i = 0; ; i = Math.Min(i + Vector128<byte>.Count, last))
            {
                Vector128<byte> sixteen = Vector128.LoadUnsafe(ref source, (nuint)i);
                if (Avx2.IsSupported)
                {
                    Avx2.ConvertToVector256Int16(sixteen).AsUInt16().StoreUnsafe(ref target, (nuint)i);
                }
                else
                {
                    (Vector128<ushort> lower, Vector128<ushort> upper) = Vector128.Widen(sixteen);
                    lower.StoreUnsafe(ref target, (nuint)i);
                    upper.StoreUnsafe(ref target, (nuint)(i + Vector128<ushort>.Count));
                }

                if (i == last)
                    return;
            }
        }

        if (length >= sizeof(ulong))
        {
            int second = length - sizeof(ulong);
            Vector128.WidenLower(Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<ulong>(ref source)).AsByte()).StoreUnsafe(ref target);
            Vector128.WidenLower(Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref source, second))).AsByte())
                .StoreUnsafe(ref target, (nuint)second);
            return;
        }

        if (length >= sizeof(uint))
        {
            // The first four and the last four, widened together.
            int second = length - sizeof(uint);
            Vector128<uint> both = Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<uint>(ref source))
                .WithElement(1, Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref source, second)));
            Vector128<ulong> characters = Vector128.WidenLower(both.AsByte()).AsUInt64();
            Unsafe.WriteUnaligned(ref Unsafe.As<ushort, byte>(ref target), characters.GetElement(0));
            Unsafe.WriteUnaligned(ref Unsafe.As<ushort, byte>(ref Unsafe.Add(ref target, second)), characters.GetElement(1));
            return;
        }

        if (length == 0)
            return;
        // The first, the middle and the last of one to three are all of them.
        target = source;
        Unsafe.Add(ref target, length >> 1) = Unsafe.Add(ref source, length >> 1);
        Unsafe.Add(ref target, length - 1) = Unsafe.Add(ref source, length - 1);
    }
}
