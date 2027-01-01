using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;

namespace Odinson.Benchmarks;

/// <summary>Times and allocations as Native AOT, where nothing depends on how far the JIT has come.</summary>
[SimpleJob(RuntimeMoniker.NativeAot10_0)]
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class JsonBenchmarks
{
    private readonly Operations _operations = new();

    [Benchmark(Baseline = true), BenchmarkCategory("Read event")]
    public Event? ReadEventSystemTextJson() => _operations.ReadEventSystemTextJson();

    [Benchmark, BenchmarkCategory("Read event")]
    public Event? ReadEventOdinson() => _operations.ReadEventOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read order")]
    public Order? ReadOrderSystemTextJson() => _operations.ReadOrderSystemTextJson();

    [Benchmark, BenchmarkCategory("Read order")]
    public Order? ReadOrderOdinson() => _operations.ReadOrderOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read catalog")]
    public Catalog? ReadCatalogSystemTextJson() => _operations.ReadCatalogSystemTextJson();

    [Benchmark, BenchmarkCategory("Read catalog")]
    public Catalog? ReadCatalogOdinson() => _operations.ReadCatalogOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write event")]
    public int WriteEventSystemTextJson() => _operations.WriteEventSystemTextJson();

    [Benchmark, BenchmarkCategory("Write event")]
    public int WriteEventOdinson() => _operations.WriteEventOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write order")]
    public int WriteOrderSystemTextJson() => _operations.WriteOrderSystemTextJson();

    [Benchmark, BenchmarkCategory("Write order")]
    public int WriteOrderOdinson() => _operations.WriteOrderOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write catalog")]
    public int WriteCatalogSystemTextJson() => _operations.WriteCatalogSystemTextJson();

    [Benchmark, BenchmarkCategory("Write catalog")]
    public int WriteCatalogOdinson() => _operations.WriteCatalogOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read account")]
    public Account? ReadAccountSystemTextJson() => _operations.ReadAccountSystemTextJson();

    [Benchmark, BenchmarkCategory("Read account")]
    public Account? ReadAccountOdinson() => _operations.ReadAccountOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read account in another order")]
    public Account? ReadAccountInOtherOrderSystemTextJson() => _operations.ReadAccountInOtherOrderSystemTextJson();

    [Benchmark, BenchmarkCategory("Read account in another order")]
    public Account? ReadAccountInOtherOrderOdinson() => _operations.ReadAccountInOtherOrderOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write account")]
    public int WriteAccountSystemTextJson() => _operations.WriteAccountSystemTextJson();

    [Benchmark, BenchmarkCategory("Write account")]
    public int WriteAccountOdinson() => _operations.WriteAccountOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read discussion")]
    public Comment? ReadDiscussionSystemTextJson() => _operations.ReadDiscussionSystemTextJson();

    [Benchmark, BenchmarkCategory("Read discussion")]
    public Comment? ReadDiscussionOdinson() => _operations.ReadDiscussionOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write discussion")]
    public int WriteDiscussionSystemTextJson() => _operations.WriteDiscussionSystemTextJson();

    [Benchmark, BenchmarkCategory("Write discussion")]
    public int WriteDiscussionOdinson() => _operations.WriteDiscussionOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read chain")]
    public Folder? ReadChainSystemTextJson() => _operations.ReadChainSystemTextJson();

    [Benchmark, BenchmarkCategory("Read chain")]
    public Folder? ReadChainOdinson() => _operations.ReadChainOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write chain")]
    public int WriteChainSystemTextJson() => _operations.WriteChainSystemTextJson();

    [Benchmark, BenchmarkCategory("Write chain")]
    public int WriteChainOdinson() => _operations.WriteChainOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read tree")]
    public Folder? ReadTreeSystemTextJson() => _operations.ReadTreeSystemTextJson();

    [Benchmark, BenchmarkCategory("Read tree")]
    public Folder? ReadTreeOdinson() => _operations.ReadTreeOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write tree")]
    public int WriteTreeSystemTextJson() => _operations.WriteTreeSystemTextJson();

    [Benchmark, BenchmarkCategory("Write tree")]
    public int WriteTreeOdinson() => _operations.WriteTreeOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write departments")]
    public int WriteDepartmentsSystemTextJson() => _operations.WriteDepartmentsSystemTextJson();

    [Benchmark, BenchmarkCategory("Write departments")]
    public int WriteDepartmentsOdinson() => _operations.WriteDepartmentsOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read messages")]
    public MessagePage? ReadMessagesSystemTextJson() => _operations.ReadMessagesSystemTextJson();

    [Benchmark, BenchmarkCategory("Read messages")]
    public MessagePage? ReadMessagesOdinson() => _operations.ReadMessagesOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write messages")]
    public int WriteMessagesSystemTextJson() => _operations.WriteMessagesSystemTextJson();

    [Benchmark, BenchmarkCategory("Write messages")]
    public int WriteMessagesOdinson() => _operations.WriteMessagesOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read currencies")]
    public CurrencyList? ReadCurrenciesSystemTextJson() => _operations.ReadCurrenciesSystemTextJson();

    [Benchmark, BenchmarkCategory("Read currencies")]
    public CurrencyList? ReadCurrenciesOdinson() => _operations.ReadCurrenciesOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write currencies")]
    public int WriteCurrenciesSystemTextJson() => _operations.WriteCurrenciesSystemTextJson();

    [Benchmark, BenchmarkCategory("Write currencies")]
    public int WriteCurrenciesOdinson() => _operations.WriteCurrenciesOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Read countries")]
    public CountryList? ReadCountriesSystemTextJson() => _operations.ReadCountriesSystemTextJson();

    [Benchmark, BenchmarkCategory("Read countries")]
    public CountryList? ReadCountriesOdinson() => _operations.ReadCountriesOdinson();

    [Benchmark(Baseline = true), BenchmarkCategory("Write countries")]
    public int WriteCountriesSystemTextJson() => _operations.WriteCountriesSystemTextJson();

    [Benchmark, BenchmarkCategory("Write countries")]
    public int WriteCountriesOdinson() => _operations.WriteCountriesOdinson();
}
