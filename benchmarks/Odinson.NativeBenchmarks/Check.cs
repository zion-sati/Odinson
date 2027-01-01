using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Odinson.Benchmarks;

// Prints the runtime, and for each document its size and a hash of what each library makes of it, so that one sees that both do
// the same.
internal static class Check
{
    public static int Run()
    {
        Console.WriteLine(RuntimeInformation.FrameworkDescription);
        Print("Event", Documents.Event, DocumentContext.Default.Event, static value => value.ToJsonUtf8Bytes(), static json => Event.FromJson(json)!);
        Print("Order", Documents.Order, DocumentContext.Default.Order, static value => value.ToJsonUtf8Bytes(), static json => Order.FromJson(json)!);
        Print("Catalog", Documents.Catalog, DocumentContext.Default.Catalog, static value => value.ToJsonUtf8Bytes(), static json => Catalog.FromJson(json)!);
        Print("Account", Documents.Account, AccountContext.Default.Account, static value => value.ToJsonUtf8Bytes(), static json => Account.FromJson(json)!);
        Print("Discussion", Documents.Discussion, DiscussionContext.Default.Comment, static value => value.ToJsonUtf8Bytes(), static json => Comment.FromJson(json)!);
        Print("Chain", Documents.Chain, FolderContext.Default.Folder, static value => value.ToJsonUtf8Bytes(), static json => Folder.FromJson(json)!);
        Print("Tree", Documents.Tree, FolderContext.Default.Folder, static value => value.ToJsonUtf8Bytes(), static json => Folder.FromJson(json)!);
        Print("Messages", Documents.Messages, MessageContext.Default.MessagePage, static value => value.ToJsonUtf8Bytes(), static json => MessagePage.FromJson(json)!);
        Print("Currencies", Documents.Currencies, CodeContext.Default.CurrencyList, static value => value.ToJsonUtf8Bytes(), static json => CurrencyList.FromJson(json)!);
        Print("Countries", Documents.Countries, CodeContext.Default.CountryList, static value => value.ToJsonUtf8Bytes(), static json => CountryList.FromJson(json)!);
        Print("Departments", Documents.Departments, DepartmentContext.Default.Department, static value => value.ToJsonUtf8Bytes(), static json => Department.FromJson(json)!);
        return 0;
    }

    private static void Print<T>(string name, T value, JsonTypeInfo<T> type, Func<T, byte[]> write, Func<byte[], T> read)
    {
        byte[] theirs = JsonSerializer.SerializeToUtf8Bytes(value, type);
        byte[] shuffled = OtherOrder.Of(theirs);
        Console.WriteLine($"{name}: {theirs.Length} bytes, {Hash(theirs):x16}");
        Console.WriteLine($"  written {Hash(write(value)):x16}");
        foreach (byte[] json in (byte[][])[theirs, shuffled])
        {
            T byThem = JsonSerializer.Deserialize(json, type)!;
            Console.WriteLine($"  read    {Hash(JsonSerializer.SerializeToUtf8Bytes(read(json), type)):x16}, System.Text.Json {Hash(JsonSerializer.SerializeToUtf8Bytes(byThem, type)):x16}");
        }
    }

    private static ulong Hash(byte[] bytes)
    {
        ulong hash = 14695981039346656037;
        foreach (byte b in bytes)
            hash = (hash ^ b) * 1099511628211;
        return hash;
    }
}
