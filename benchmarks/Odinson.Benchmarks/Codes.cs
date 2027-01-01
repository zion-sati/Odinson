using System.Text.Json.Serialization;

namespace Odinson.Benchmarks;

// Enums by name. The currencies have many names, and their values go up one by one.
[JsonConverter(typeof(JsonStringEnumConverter<Currency>))]
public enum Currency
{
    AED, ARS, AUD, BGN, BHD, BRL, CAD, CHF, CLP, CNY, COP, CRC, CZK, DKK, DOP, DZD, EGP, EUR, GBP, GEL, GHS, HKD, HUF, IDR, ILS, INR,
    ISK, JOD, JPY, KES, KRW, KWD, KZT, LKR, MAD, MXN, MYR, NGN, NOK, NZD, OMR, PEN, PHP, PKR, PLN, QAR, RON, RSD, RUB, SAR, SEK, SGD,
    THB, TND, TRY, TWD, TZS, UAH, UGX, USD, UYU, VND, XAF, XOF, ZAR,
}

// The countries of the European Union with their numbers from ISO 3166: fewer names, and values far apart.
[JsonConverter(typeof(JsonStringEnumConverter<Country>))]
public enum Country
{
    Austria = 40,
    Belgium = 56,
    Bulgaria = 100,
    Croatia = 191,
    Cyprus = 196,
    Czechia = 203,
    Denmark = 208,
    Estonia = 233,
    Finland = 246,
    France = 250,
    Germany = 276,
    Greece = 300,
    Hungary = 348,
    Ireland = 372,
    Italy = 380,
    Latvia = 428,
    Lithuania = 440,
    Luxembourg = 442,
    Malta = 470,
    Netherlands = 528,
    Poland = 616,
    Portugal = 620,
    Romania = 642,
    Slovakia = 703,
    Slovenia = 705,
    Spain = 724,
    Sweden = 752,
}

[Json]
public partial class CurrencyList
{
    public List<Currency> Currencies { get; set; } = [];
}

[Json]
public partial class CountryList
{
    public List<Country> Countries { get; set; } = [];
}

[JsonSerializable(typeof(CurrencyList))]
[JsonSerializable(typeof(CountryList))]
internal sealed partial class CodeContext : JsonSerializerContext;

// So many that a processor can't learn their order.
internal static class SampleCodes
{
    private const int Count = 10_000;

    public static CurrencyList CreateCurrencies() => new() { Currencies = Pick<Currency>() };

    public static CountryList CreateCountries() => new() { Countries = Pick<Country>() };

    private static List<T> Pick<T>()
        where T : struct, Enum
        => [.. new Random(1).GetItems(Enum.GetValues<T>(), Count)];
}
