using System.Diagnostics;

namespace Odinson.Benchmarks;

// Runs one operation a given number of times, as Native AOT for perf to count, and prints the best time of several rounds.
internal static class Program
{
    private const int Rounds = 5;

    public static int Main(string[] args)
    {
        if (args is ["Check"])
            return Check.Run();
        if (args is ["Allocations"])
            return Allocations.Run();
        if (args is not [var name, var count] || !int.TryParse(count, out int times) || Find(name) is not { } run)
        {
            Console.Error.WriteLine("Usage: Odinson.NativeBenchmarks <operation> <times>");
            return 1;
        }

        WarmUp.Run(run);
        TimeSpan best = TimeSpan.MaxValue;
        using (new PerfControl(Environment.GetEnvironmentVariable("PERF_COMMANDS"), Environment.GetEnvironmentVariable("PERF_ANSWERS")))
        {
            for (int round = 0; round < Rounds; round++)
            {
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < times; i++)
                    run();
                TimeSpan time = Stopwatch.GetElapsedTime(start);
                best = time < best ? time : best;
            }
        }

        Console.WriteLine($"{name} {best.TotalNanoseconds / times:F1} ns");
        return 0;
    }

    private static Action? Find(string name)
    {
        var operations = new Operations();
        return name switch
        {
            nameof(Operations.ReadEventSystemTextJson) => () => operations.ReadEventSystemTextJson(),
            nameof(Operations.ReadEventOdinson) => () => operations.ReadEventOdinson(),
            nameof(Operations.ReadOrderSystemTextJson) => () => operations.ReadOrderSystemTextJson(),
            nameof(Operations.ReadOrderOdinson) => () => operations.ReadOrderOdinson(),
            nameof(Operations.ReadCatalogSystemTextJson) => () => operations.ReadCatalogSystemTextJson(),
            nameof(Operations.ReadCatalogOdinson) => () => operations.ReadCatalogOdinson(),
            nameof(Operations.WriteEventSystemTextJson) => () => operations.WriteEventSystemTextJson(),
            nameof(Operations.WriteEventOdinson) => () => operations.WriteEventOdinson(),
            nameof(Operations.WriteOrderSystemTextJson) => () => operations.WriteOrderSystemTextJson(),
            nameof(Operations.WriteOrderOdinson) => () => operations.WriteOrderOdinson(),
            nameof(Operations.WriteCatalogSystemTextJson) => () => operations.WriteCatalogSystemTextJson(),
            nameof(Operations.WriteCatalogOdinson) => () => operations.WriteCatalogOdinson(),
            nameof(Operations.ReadAccountSystemTextJson) => () => operations.ReadAccountSystemTextJson(),
            nameof(Operations.ReadAccountOdinson) => () => operations.ReadAccountOdinson(),
            nameof(Operations.ReadAccountInOtherOrderSystemTextJson) => () => operations.ReadAccountInOtherOrderSystemTextJson(),
            nameof(Operations.ReadAccountInOtherOrderOdinson) => () => operations.ReadAccountInOtherOrderOdinson(),
            nameof(Operations.WriteAccountSystemTextJson) => () => operations.WriteAccountSystemTextJson(),
            nameof(Operations.WriteAccountOdinson) => () => operations.WriteAccountOdinson(),
            nameof(Operations.ReadDiscussionSystemTextJson) => () => operations.ReadDiscussionSystemTextJson(),
            nameof(Operations.ReadDiscussionOdinson) => () => operations.ReadDiscussionOdinson(),
            nameof(Operations.WriteDiscussionSystemTextJson) => () => operations.WriteDiscussionSystemTextJson(),
            nameof(Operations.WriteDiscussionOdinson) => () => operations.WriteDiscussionOdinson(),
            nameof(Operations.ReadChainSystemTextJson) => () => operations.ReadChainSystemTextJson(),
            nameof(Operations.ReadChainOdinson) => () => operations.ReadChainOdinson(),
            nameof(Operations.WriteChainSystemTextJson) => () => operations.WriteChainSystemTextJson(),
            nameof(Operations.WriteChainOdinson) => () => operations.WriteChainOdinson(),
            nameof(Operations.ReadTreeSystemTextJson) => () => operations.ReadTreeSystemTextJson(),
            nameof(Operations.ReadTreeOdinson) => () => operations.ReadTreeOdinson(),
            nameof(Operations.WriteTreeSystemTextJson) => () => operations.WriteTreeSystemTextJson(),
            nameof(Operations.WriteTreeOdinson) => () => operations.WriteTreeOdinson(),
            nameof(Operations.WriteDepartmentsSystemTextJson) => () => operations.WriteDepartmentsSystemTextJson(),
            nameof(Operations.WriteDepartmentsOdinson) => () => operations.WriteDepartmentsOdinson(),
            nameof(Operations.ReadMessagesSystemTextJson) => () => operations.ReadMessagesSystemTextJson(),
            nameof(Operations.ReadMessagesOdinson) => () => operations.ReadMessagesOdinson(),
            nameof(Operations.WriteMessagesSystemTextJson) => () => operations.WriteMessagesSystemTextJson(),
            nameof(Operations.WriteMessagesOdinson) => () => operations.WriteMessagesOdinson(),
            nameof(Operations.ReadCurrenciesSystemTextJson) => () => operations.ReadCurrenciesSystemTextJson(),
            nameof(Operations.ReadCurrenciesOdinson) => () => operations.ReadCurrenciesOdinson(),
            nameof(Operations.WriteCurrenciesSystemTextJson) => () => operations.WriteCurrenciesSystemTextJson(),
            nameof(Operations.WriteCurrenciesOdinson) => () => operations.WriteCurrenciesOdinson(),
            nameof(Operations.ReadCountriesSystemTextJson) => () => operations.ReadCountriesSystemTextJson(),
            nameof(Operations.ReadCountriesOdinson) => () => operations.ReadCountriesOdinson(),
            nameof(Operations.WriteCountriesSystemTextJson) => () => operations.WriteCountriesSystemTextJson(),
            nameof(Operations.WriteCountriesOdinson) => () => operations.WriteCountriesOdinson(),
            _ => null,
        };
    }
}
