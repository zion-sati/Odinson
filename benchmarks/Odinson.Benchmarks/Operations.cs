using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Odinson.Benchmarks;

// What is measured: each document from UTF-8 bytes to an object, and from the object to a buffer that is used again.
internal sealed class Operations
{
    private const int OutputSize = 1 << 21;

    private readonly byte[] _event = Documents.Event.ToJsonUtf8Bytes();
    private readonly byte[] _order = Documents.Order.ToJsonUtf8Bytes();
    private readonly byte[] _catalog = Documents.Catalog.ToJsonUtf8Bytes();
    private readonly byte[] _account = Documents.Account.ToJsonUtf8Bytes();
    private readonly byte[] _discussion = Documents.Discussion.ToJsonUtf8Bytes();
    private readonly byte[] _chain = Documents.Chain.ToJsonUtf8Bytes();
    private readonly byte[] _tree = Documents.Tree.ToJsonUtf8Bytes();
    private readonly byte[] _messages = SampleMessages.Create();
    private readonly byte[] _currencies = Documents.Currencies.ToJsonUtf8Bytes();
    private readonly byte[] _countries = Documents.Countries.ToJsonUtf8Bytes();
    private readonly byte[] _accountInOtherOrder = OtherOrder.Of(Documents.Account.ToJsonUtf8Bytes());
    private readonly ArrayBufferWriter<byte> _output = new(OutputSize);
    private readonly Utf8JsonWriter _writer;

    public Operations() => _writer = new Utf8JsonWriter(_output);

    public Event? ReadEventSystemTextJson() => JsonSerializer.Deserialize(_event, DocumentContext.Default.Event);

    public Event? ReadEventOdinson() => Event.FromJson(_event);

    public Order? ReadOrderSystemTextJson() => JsonSerializer.Deserialize(_order, DocumentContext.Default.Order);

    public Order? ReadOrderOdinson() => Order.FromJson(_order);

    public Catalog? ReadCatalogSystemTextJson() => JsonSerializer.Deserialize(_catalog, DocumentContext.Default.Catalog);

    public Catalog? ReadCatalogOdinson() => Catalog.FromJson(_catalog);

    public Account? ReadAccountSystemTextJson() => JsonSerializer.Deserialize(_account, AccountContext.Default.Account);

    public Account? ReadAccountOdinson() => Account.FromJson(_account);

    public Account? ReadAccountInOtherOrderSystemTextJson() => JsonSerializer.Deserialize(_accountInOtherOrder, AccountContext.Default.Account);

    public Account? ReadAccountInOtherOrderOdinson() => Account.FromJson(_accountInOtherOrder);

    public Comment? ReadDiscussionSystemTextJson() => JsonSerializer.Deserialize(_discussion, DiscussionContext.Default.Comment);

    public Comment? ReadDiscussionOdinson() => Comment.FromJson(_discussion);

    public Folder? ReadChainSystemTextJson() => JsonSerializer.Deserialize(_chain, FolderContext.Default.Folder);

    public Folder? ReadChainOdinson() => Folder.FromJson(_chain);

    public Folder? ReadTreeSystemTextJson() => JsonSerializer.Deserialize(_tree, FolderContext.Default.Folder);

    public Folder? ReadTreeOdinson() => Folder.FromJson(_tree);

    public MessagePage? ReadMessagesSystemTextJson() => JsonSerializer.Deserialize(_messages, MessageContext.Default.MessagePage);

    public MessagePage? ReadMessagesOdinson() => MessagePage.FromJson(_messages);

    public CurrencyList? ReadCurrenciesSystemTextJson() => JsonSerializer.Deserialize(_currencies, CodeContext.Default.CurrencyList);

    public CurrencyList? ReadCurrenciesOdinson() => CurrencyList.FromJson(_currencies);

    public CountryList? ReadCountriesSystemTextJson() => JsonSerializer.Deserialize(_countries, CodeContext.Default.CountryList);

    public CountryList? ReadCountriesOdinson() => CountryList.FromJson(_countries);

    public int WriteEventSystemTextJson() => Write(Documents.Event, DocumentContext.Default.Event);

    public int WriteEventOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Event.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteOrderSystemTextJson() => Write(Documents.Order, DocumentContext.Default.Order);

    public int WriteOrderOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Order.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteCatalogSystemTextJson() => Write(Documents.Catalog, DocumentContext.Default.Catalog);

    public int WriteCatalogOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Catalog.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteAccountSystemTextJson() => Write(Documents.Account, AccountContext.Default.Account);

    public int WriteAccountOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Account.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteDiscussionSystemTextJson() => Write(Documents.Discussion, DiscussionContext.Default.Comment);

    public int WriteDiscussionOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Discussion.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteChainSystemTextJson() => Write(Documents.Chain, FolderContext.Default.Folder);

    public int WriteChainOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Chain.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteTreeSystemTextJson() => Write(Documents.Tree, FolderContext.Default.Folder);

    public int WriteTreeOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Tree.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteDepartmentsSystemTextJson() => Write(Documents.Departments, DepartmentContext.Default.Department);

    public int WriteDepartmentsOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Departments.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteMessagesSystemTextJson() => Write(Documents.Messages, MessageContext.Default.MessagePage);

    public int WriteMessagesOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Messages.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteCurrenciesSystemTextJson() => Write(Documents.Currencies, CodeContext.Default.CurrencyList);

    public int WriteCurrenciesOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Currencies.WriteJson(_output);
        return _output.WrittenCount;
    }

    public int WriteCountriesSystemTextJson() => Write(Documents.Countries, CodeContext.Default.CountryList);

    public int WriteCountriesOdinson()
    {
        _output.ResetWrittenCount();
        Documents.Countries.WriteJson(_output);
        return _output.WrittenCount;
    }

    private int Write<T>(T value, JsonTypeInfo<T> type)
    {
        _output.ResetWrittenCount();
        _writer.Reset();
        JsonSerializer.Serialize(_writer, value, type);
        _writer.Flush();
        return _output.WrittenCount;
    }
}
