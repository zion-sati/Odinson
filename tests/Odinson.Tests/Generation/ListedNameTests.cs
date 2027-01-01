using System.Reflection;
using Microsoft.CodeAnalysis;

namespace Odinson.Tests.Generation;

// Where the methods of listed types are found, and where not.
public sealed class ListedNameTests
{
    private const string Page = "public class Page<T> { public T? First { get; init; } } public class Order { public int Id { get; set; } }";
    private const string Lists = "[assembly: Json(typeof(Page<Order>))] [assembly: Json(typeof(Order))] ";

    // Two classes with the same methods would make every call ambiguous.
    [Fact]
    public void AProjectAndAFriendCanListTheSameType()
    {
        Compiled compiled = Compiled.Against("[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"Sample\")]" + Lists + Page,
            Lists + "public static class S { public static string Run() => Page<Order>.FromJson(\"{\\\"First\\\":{\\\"Id\\\":3}}\")!.ToJson(); }");

        Assert.Empty(compiled.Diagnostics);
        Assert.Empty(compiled.Problems);
        Assert.Equal("{\"First\":{\"Id\":3}}", compiled.Load().GetType("S")!.GetMethod("Run")!.Invoke(null, null));
    }

    [Fact]
    public void AListIsForItsOwnProjectOnly()
    {
        Compiled compiled = Compiled.Against("[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"Sample\")]" + Lists + Page,
            "public static class S { public static string Run() => new Page<Order>().ToJson(); }");

        Assert.Equal("CS1061", Assert.Single(compiled.Problems).Id);
    }

    // The library's type was made with the library's list.
    [Fact]
    public void AMarkedTypeOfALibraryBringsItsListedMembers()
    {
        Compiled compiled = Compiled.Against(Lists + Page + "[Json] public partial class Book { public Page<Order>? Page { get; set; } }",
            "[Json] public partial class Shelf { public Book? Book { get; set; } } public static class S { public static string Run() => Shelf.FromJson(\"{\\\"Book\\\":{\\\"Page\\\":{\\\"First\\\":{\\\"Id\\\":3}}}}\")!.ToJson(); }");

        Assert.Empty(compiled.Diagnostics);
        Assert.Empty(compiled.Problems);
        Assert.Equal("{\"Book\":{\"Page\":{\"First\":{\"Id\":3}}}}", compiled.Load().GetType("S")!.GetMethod("Run")!.Invoke(null, null));
    }

    [Theory]
    [InlineData("new List<string>().ToJson()")]
    [InlineData("List<string>.FromJson(\"[]\")")]
    [InlineData("new Page<string>().ToJson()")]
    [InlineData("Page<string>.FromJson(\"{}\")")]
    [InlineData("new List<object>().ToJson()")]
    [InlineData("new Order[0].ToJson()")]
    [InlineData("\"\".ToJson()")]
    public void NoOtherTypeGetsTheMethods(string call)
    {
        var compiled = new Compiled(Lists + "[assembly: Json(typeof(List<Order>))] public static class S { public static object? Run() => " + call + "; }" + Page);

        Assert.Empty(compiled.Diagnostics);
        Assert.StartsWith("CS", Assert.Single(compiled.Problems).Id, StringComparison.Ordinal);
    }

    [Fact]
    public void AClassOfTheUserKeepsItsName()
    {
        var compiled = new Compiled("[assembly: Json(typeof(Page<Order>))] [assembly: Json(typeof(Order))] public static class PageOfOrderJson; public static class OrderJson2;" + Page +
            "public static class S { public static string Run() => new Page<Order> { First = new() }.ToJson(); }");

        Assert.Empty(compiled.Problems);
        Assert.Equal("""{"First":{"Id":0}}""", Run(compiled));
    }

    [Fact]
    public void ANamespaceOrImportedTypeKeepsItsName()
    {
        var sameAssemblyNamespace = new Compiled(
            "[assembly: Json(typeof(OrderJson.Order))] namespace OrderJson { public class Order { public int Id { get; set; } } }" +
            "public static class S { public static string Run() => OrderJson.Order.FromJson(\"{\\\"Id\\\":7}\")!.ToJson(); }");
        Assert.Empty(sameAssemblyNamespace.Diagnostics);
        Assert.Empty(sameAssemblyNamespace.Problems);
        Assert.Equal("""{"Id":7}""", Run(sameAssemblyNamespace));

        Compiled importedType = Compiled.Against(
            "public static class OrderJson { public static int Value => 1; } namespace Other { public class Order { public int Id { get; set; } } }",
            "[assembly: Json(typeof(Other.Order))] public static class S { public static string Run() => Other.Order.FromJson(\"{\\\"Id\\\":8}\")!.ToJson(); }");
        Assert.Empty(importedType.Diagnostics);
        Assert.Empty(importedType.Problems);
        Assert.Equal("""{"Id":8}""", Run(importedType));

        Compiled importedNamespace = Compiled.Against(
            "namespace OrderJson { public class Helper; } namespace Other { public class Order { public int Id { get; set; } } }",
            "[assembly: Json(typeof(Other.Order))] public static class S { public static string Run() => Other.Order.FromJson(\"{\\\"Id\\\":9}\")!.ToJson(); }");
        Assert.Empty(importedNamespace.Diagnostics);
        Assert.Empty(importedNamespace.Problems);
        Assert.Equal("""{"Id":9}""", Run(importedNamespace));
    }

    // The runtime finds a setter only if the constraints are those of the type.
    [Theory]
    [InlineData("T", "int", "1")]
    [InlineData("T", "string", "\"a\"")]
    [InlineData("T", "int", "1", "where T : struct")]
    [InlineData("T", "int", "1", "where T : unmanaged")]
    [InlineData("T", "string", "\"a\"", "where T : class")]
    [InlineData("T", "string", "\"a\"", "where T : class?")]
    [InlineData("T", "string", "\"a\"", "where T : notnull")]
    [InlineData("T", "B", "{\"N\":1}", "where T : B, new()")]
    [InlineData("T", "int", "1", "where T : System.IComparable<T>, System.IFormattable")]
    [InlineData("T", "int", "1", "where T : allows ref struct")]
    [InlineData("@class", "int", "1", "where @class : struct")]
    public void AnInitOnlyMemberIsSetWhateverTheConstraints(string parameter, string argument, string json, string constraints = "")
    {
        var compiled = new Compiled($$"""
            [assembly: Json(typeof(P<{{argument}}>))] [assembly: Json(typeof(O<{{argument}}>.I<{{argument}}>))]
            [Json] public partial class B { public int N { get; set; } }
            public class P<{{parameter}}> {{constraints}} { public {{(constraints.Contains("allows", StringComparison.Ordinal) ? "int" : parameter)}} X { get; init; } = default!; }
            public class O<{{parameter}}> {{constraints}} { public class I<U> { public U X { get; init; } = default!; public Dictionary<string, U[]>? Y { get; init; } } }
            public static class S
            {
                public static string Run() => P<{{argument}}>.FromJson({{Quote($"{{\"X\":{json}}}")}})!.ToJson() + O<{{argument}}>.I<{{argument}}>.FromJson({{Quote($"{{\"X\":{json},\"Y\":{{\"k\":[{json}]}}}}")}})!.ToJson();
            }
            """);

        Assert.Empty(compiled.Diagnostics);
        Assert.Empty(compiled.Problems);
        Assert.Equal($$$"""{"X":{{{json}}}}{"X":{{{json}}},"Y":{"k":[{{{json}}}]}}""", Run(compiled));
    }

    private static string Quote(string text) => $"\"{text.Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    private static string Run(Compiled compiled)
    {
        try
        {
            return (string)compiled.Load().GetType("S")!.GetMethod("Run")!.Invoke(null, null)!;
        }
        catch (TargetInvocationException error)
        {
            return error.InnerException!.ToString();
        }
    }
}
