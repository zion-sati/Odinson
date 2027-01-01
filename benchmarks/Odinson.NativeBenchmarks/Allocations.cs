namespace Odinson.Benchmarks;

// Prints how many bytes each operation allocates with each library, and how many of them are the result itself: what is still
// there after a collection, for as long as the caller keeps the object.
internal static class Allocations
{
    public static int Run()
    {
        var operations = new Operations();
        Console.WriteLine($"{"",-26}{"System.Text.Json",18}{"Odinson",12}{"result",12}");
        PrintRead("ReadEvent", 100_000, operations.ReadEventSystemTextJson, operations.ReadEventOdinson);
        PrintWrite("WriteEvent", 100_000, operations.WriteEventSystemTextJson, operations.WriteEventOdinson);
        PrintRead("ReadOrder", 10_000, operations.ReadOrderSystemTextJson, operations.ReadOrderOdinson);
        PrintWrite("WriteOrder", 10_000, operations.WriteOrderSystemTextJson, operations.WriteOrderOdinson);
        PrintRead("ReadAccount", 500, operations.ReadAccountSystemTextJson, operations.ReadAccountOdinson);
        PrintRead("ReadAccountInOtherOrder", 500, operations.ReadAccountInOtherOrderSystemTextJson, operations.ReadAccountInOtherOrderOdinson);
        PrintWrite("WriteAccount", 500, operations.WriteAccountSystemTextJson, operations.WriteAccountOdinson);
        PrintRead("ReadDiscussion", 1000, operations.ReadDiscussionSystemTextJson, operations.ReadDiscussionOdinson);
        PrintWrite("WriteDiscussion", 1000, operations.WriteDiscussionSystemTextJson, operations.WriteDiscussionOdinson);
        PrintRead("ReadChain", 5000, operations.ReadChainSystemTextJson, operations.ReadChainOdinson);
        PrintWrite("WriteChain", 5000, operations.WriteChainSystemTextJson, operations.WriteChainOdinson);
        PrintRead("ReadTree", 50, operations.ReadTreeSystemTextJson, operations.ReadTreeOdinson);
        PrintWrite("WriteTree", 50, operations.WriteTreeSystemTextJson, operations.WriteTreeOdinson);
        PrintWrite("WriteDepartments", 1000, operations.WriteDepartmentsSystemTextJson, operations.WriteDepartmentsOdinson);
        PrintRead("ReadMessages", 500, operations.ReadMessagesSystemTextJson, operations.ReadMessagesOdinson);
        PrintWrite("WriteMessages", 500, operations.WriteMessagesSystemTextJson, operations.WriteMessagesOdinson);
        PrintRead("ReadCurrencies", 100, operations.ReadCurrenciesSystemTextJson, operations.ReadCurrenciesOdinson);
        PrintWrite("WriteCurrencies", 100, operations.WriteCurrenciesSystemTextJson, operations.WriteCurrenciesOdinson);
        PrintRead("ReadCountries", 100, operations.ReadCountriesSystemTextJson, operations.ReadCountriesOdinson);
        PrintWrite("WriteCountries", 100, operations.WriteCountriesSystemTextJson, operations.WriteCountriesOdinson);
        PrintRead("ReadCatalog", 20, operations.ReadCatalogSystemTextJson, operations.ReadCatalogOdinson);
        PrintWrite("WriteCatalog", 20, operations.WriteCatalogSystemTextJson, operations.WriteCatalogOdinson);
        return 0;
    }

    private static void PrintRead<T>(string name, int times, Func<T?> theirs, Func<T?> ours)
        where T : class
        => Console.WriteLine($"{name,-26}{Allocated(times, theirs),18:N0}{Allocated(times, ours),12:N0}{Kept(times, ours),12:N0}");

    private static void PrintWrite(string name, int times, Func<int> theirs, Func<int> ours)
        => Console.WriteLine($"{name,-26}{Allocated(times, theirs),18:N0}{Allocated(times, ours),12:N0}");

    private static double Allocated<T>(int times, Func<T> run)
    {
        // What is created at the first use, or for a pool that fills, belongs to no single operation.
        for (int i = 0; i < times; i++)
            run();
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < times; i++)
            run();
        return (GC.GetAllocatedBytesForCurrentThread() - start) / (double)times;
    }

    private static double Kept<T>(int times, Func<T?> read)
        where T : class
    {
        var results = new T?[times];
        long start = Live();
        for (int i = 0; i < times; i++)
            results[i] = read();
        long end = Live();
        GC.KeepAlive(results);
        return (end - start) / (double)times;
    }

    private static long Live()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        return GC.GetTotalMemory(forceFullCollection: true);
    }
}
