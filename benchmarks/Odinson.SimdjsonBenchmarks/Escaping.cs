namespace Odinson.SimdjsonBenchmarks;

// Whether text outside ASCII is written as it is, as simdjson writes it. Set by -p:Escaping=Relaxed.
internal static class Escaping
{
#if RELAXED
    public const bool IsRelaxed = true;
#else
    public const bool IsRelaxed = false;
#endif
}
