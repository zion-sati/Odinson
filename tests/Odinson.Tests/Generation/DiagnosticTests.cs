using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Odinson.Tests.Generation;

public sealed class DiagnosticTests
{
    // Never wrong code instead of a message: the message is the only thing that the generator gives.
    [Fact]
    public void HalfACharacterIsNoName()
    {
        const string Source = "[JsonConverter(typeof(JsonStringEnumConverter<E>))] enum E { [JsonStringEnumMemberName(\"a\\ud800\")] X } [Json] partial class A { public E B { get; set; } }";

        Assert.StartsWith("ODIN012", Assert.Single(new Compiled(Source).Diagnostics), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[Json] class A;", "ODIN001 'A' must be partial, so that Odinson can add its methods")]
    [InlineData("class O { [Json] partial class A; }", "ODIN001 'O' must be partial, so that Odinson can add its methods")]
    [InlineData("[Json] static partial class A;", "ODIN002 'A' can't have [Json]: it is static")]
    [InlineData("[Json] abstract partial class A;", "ODIN002 'A' can't have [Json]: it is abstract and has no list of derived types")]
    [InlineData("[Json] ref partial struct A;", "ODIN002 'A' can't have [Json]: it is a ref struct")]
    [InlineData("[Json] file partial class A;", "ODIN002 'A' can't have [Json]: it is local to its file")]
    [InlineData("[Json] partial class A<T>;", "ODIN002 'A' can't have [Json]: it is generic, or inside a generic type. List each one that you use instead, such as [assembly: Json(typeof(Page<Order>))]")]
    [InlineData("[Json] partial class A : List<int>;", "ODIN002 'A' can't have [Json]: it is a collection")]
    [InlineData("partial class O<T> { [Json] partial class A; }", "ODIN002 'A' can't have [Json]: it is generic, or inside a generic type. List each one that you use instead, such as [assembly: Json(typeof(Page<Order>))]")]
    [InlineData("[Json] partial class A { public object? X { get; set; } }", "ODIN003 The type 'object?' of 'A.X' is not supported. Use JsonAny in place of 'object' for any JSON value, or a base type with [JsonDerivedType] if you know the types.")]
    [InlineData("[Json] partial class A { public dynamic? X { get; set; } }", "ODIN003 The type 'dynamic?' of 'A.X' is not supported. Use JsonAny in place of 'dynamic' for any JSON value, or a base type with [JsonDerivedType] if you know the types.")]
    [InlineData("[Json] partial class A { public object[]? X { get; set; } }", "ODIN003 The type 'object[]?' of 'A.X' is not supported. Use JsonAny in place of 'object' for any JSON value, or a base type with [JsonDerivedType] if you know the types.")]
    [InlineData("[Json] partial class A { public List<object?>? X { get; set; } }", "ODIN003 The type 'System.Collections.Generic.List<object?>?' of 'A.X' is not supported. Use JsonAny in place of 'object' for any JSON value, or a base type with [JsonDerivedType] if you know the types.")]
    [InlineData("[Json] partial class A { public Dictionary<string, object>? X { get; set; } }", "ODIN003 The type 'System.Collections.Generic.Dictionary<string, object>?' of 'A.X' is not supported. Use JsonAny in place of 'object' for any JSON value, or a base type with [JsonDerivedType] if you know the types.")]
    [InlineData("[Json] partial class A { public System.Text.Json.JsonElement X { get; set; } }", "ODIN003 The type 'System.Text.Json.JsonElement' of 'A.X' is not supported. Use JsonAny in place of 'System.Text.Json.JsonElement'.")]
    [InlineData("[Json] partial class A { public System.Text.Json.JsonDocument? X { get; set; } }", "ODIN003 The type 'System.Text.Json.JsonDocument?' of 'A.X' is not supported. Use JsonAny in place of 'System.Text.Json.JsonDocument'.")]
    [InlineData("[Json] partial class A { public System.Text.Json.Nodes.JsonObject? X { get; set; } }", "ODIN003 The type 'System.Text.Json.Nodes.JsonObject?' of 'A.X' is not supported. Use JsonAny in place of 'System.Text.Json.Nodes.JsonObject'.")]
    [InlineData("class B; [Json] partial class A { public B? X { get; set; } }", "ODIN003 The type 'B?' of 'A.X' is not supported. Mark 'B' with [Json], or leave the member out with [JsonIgnore].")]
    [InlineData("struct B; [Json] partial class A { public B? X { get; set; } }", "ODIN003 The type 'B?' of 'A.X' is not supported. Mark 'B' with [Json], or leave the member out with [JsonIgnore].")]
    [InlineData("class B; [Json] partial class A { public List<B>? X { get; set; } }", "ODIN003 The type 'System.Collections.Generic.List<B>?' of 'A.X' is not supported. Mark 'B' with [Json], or leave the member out with [JsonIgnore].")]
    [InlineData("[Json] partial class A { public Odinson.JsonAttribute? X { get; set; } }", "ODIN003 The type 'Odinson.JsonAttribute?' of 'A.X' is not supported. List it with [assembly: Json(typeof(Odinson.JsonAttribute))], give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("[Json] partial class A { public System.Text.StringBuilder? X { get; set; } }", "ODIN003 The type 'System.Text.StringBuilder?' of 'A.X' is not supported. Give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("interface B; [Json] partial class A { public B? X { get; set; } }", "ODIN003 The type 'B?' of 'A.X' is not supported. Give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("class B<T>; [Json] partial class A { public B<int>? X { get; set; } }", "ODIN003 The type 'B<int>?' of 'A.X' is not supported. List it with [assembly: Json(typeof(B<int>))], give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("class L : List<int>; [Json] partial class A { public L? X { get; set; } }", "ODIN003 The type 'L?' of 'A.X' is not supported. Give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("[Json] partial class A { public Action? X { get; set; } }", "ODIN003 The type 'System.Action?' of 'A.X' is not supported. Give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("[Json] partial class A { public int[,]? X { get; set; } }", "ODIN003 The type 'int[*,*]?' of 'A.X' is not supported. Give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("[Json] partial class A { public Dictionary<double, int>? X { get; set; } }", "ODIN003 The type 'System.Collections.Generic.Dictionary<double, int>?' of 'A.X' is not supported. Give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("[Json] partial class A { public Dictionary<object, int>? X { get; set; } }", "ODIN003 The type 'System.Collections.Generic.Dictionary<object, int>?' of 'A.X' is not supported. Give the member a converter with [JsonConverter], or leave it out with [JsonIgnore].")]
    [InlineData("[Json] partial class A { [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public string? X { get; set; } }", "ODIN013 'A.X' has [JsonNumberHandling], but it is neither a number nor a collection of numbers")]
    [InlineData("[Json] partial class A { [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public DayOfWeek X { get; set; } }", "ODIN013 'A.X' has [JsonNumberHandling], but it is neither a number nor a collection of numbers")]
    [InlineData("[Json] partial class A { [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public bool X { get; set; } }", "ODIN013 'A.X' has [JsonNumberHandling], but it is neither a number nor a collection of numbers")]
    [InlineData("[Json] partial class A { [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public List<string>? X { get; set; } }", "ODIN013 'A.X' has [JsonNumberHandling], but it is neither a number nor a collection of numbers")]
    [InlineData("[Json] partial class A { [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public int[][]? X { get; set; } }", "ODIN013 'A.X' has [JsonNumberHandling], but it is neither a number nor a collection of numbers")]
    [InlineData("[Json] partial class A { [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public Dictionary<int, string>? X { get; set; } }", "ODIN013 'A.X' has [JsonNumberHandling], but it is neither a number nor a collection of numbers")]
    [InlineData("[Json] partial class A { [JsonExtensionData] public Dictionary<string, Odinson.JsonAny>? X { get; set; } [JsonExtensionData] public Dictionary<string, Odinson.JsonAny>? Y { get; set; } }", "ODIN014 'A.Y' can't keep the members that its type doesn't know: the type has another one")]
    [InlineData("[Json, JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)] partial class A { [JsonExtensionData] public Dictionary<string, Odinson.JsonAny>? X { get; set; } }", "ODIN014 'A.X' can't keep the members that its type doesn't know: the type rejects unknown members")]
    [InlineData("[Json] partial class A { public A(Dictionary<string, Odinson.JsonAny>? x) => X = x; [JsonExtensionData] public Dictionary<string, Odinson.JsonAny>? X { get; set; } }", "ODIN014 'A.X' can't keep the members that its type doesn't know: it is set through the constructor")]
    [InlineData("[Json] partial class A { [JsonExtensionData] public required Dictionary<string, Odinson.JsonAny>? X { get; set; } }", "ODIN014 'A.X' can't keep the members that its type doesn't know: it is required")]
    [InlineData("[Json] partial class A { [JsonExtensionData][JsonRequired] public Dictionary<string, Odinson.JsonAny>? X { get; set; } }", "ODIN014 'A.X' can't keep the members that its type doesn't know: it is required")]
    [InlineData("[Json] partial class A { [JsonExtensionData] public Dictionary<int, Odinson.JsonAny>? X { get; set; } }", "ODIN014 'A.X' can't keep the members that its type doesn't know: its type is not Dictionary<string, JsonAny> or IDictionary<string, JsonAny>")]
    [InlineData("[Json] partial class A { [JsonExtensionData] public Dictionary<string, int>? X { get; set; } }", "ODIN014 'A.X' can't keep the members that its type doesn't know: its type is not Dictionary<string, JsonAny> or IDictionary<string, JsonAny>")]
    [InlineData("[Json] partial class A { [JsonExtensionData] public Dictionary<string, Odinson.JsonAny> X { get; } = []; }", "ODIN014 'A.X' can't keep the members that its type doesn't know: it needs a getter and a setter")]
    [InlineData("[Json] partial class A { [JsonExtensionData] public Dictionary<string, Odinson.JsonAny>? X { set { } } }", "ODIN014 'A.X' can't keep the members that its type doesn't know: it needs a getter and a setter")]
    [InlineData("[Json] partial class A { [JsonPropertyName(\"a\\ud800\")] public int X { get; set; } }", "ODIN023 The JSON name of 'A.X' has half of a surrogate pair")]
    [InlineData("[Json] partial class A { [JsonPropertyName(\"\\udc00a\"), JsonIgnore] public int X { get; set; } }", "ODIN023 The JSON name of 'A.X' has half of a surrogate pair")]
    [InlineData("[Json] partial record A([property: JsonPropertyName(\"a\\ud800\")] int X);", "ODIN023 The JSON name of 'A.X' has half of a surrogate pair")]
    [InlineData("[Json, JsonPolymorphic] partial class A;", "ODIN015 The derived types of 'A' can't be used: it lists none with [JsonDerivedType]")]
    [InlineData("[Json, JsonPolymorphic(TypeDiscriminatorPropertyName = \"k\\ud800\"), JsonDerivedType(typeof(A), \"a\")] partial class A;", "ODIN015 The derived types of 'A' can't be used: the name of the member that says the type has half of a surrogate pair")]
    [InlineData("[Json, JsonDerivedType(typeof(A), \"a\")] abstract partial class A;", "ODIN015 The derived types of 'A' can't be used: 'A' is abstract")]
    [InlineData("[Json] partial class A { public A(int a) { } public A(string b) { } }", "ODIN005 'A' has no constructor that Odinson can choose. Give it one without parameters, or mark one with [JsonConstructor].")]
    [InlineData("[Json] partial class A { private A() { } }", "ODIN005 'A' has no constructor that Odinson can choose. Give it one without parameters, or mark one with [JsonConstructor].")]
    [InlineData("[Json] partial class A { public A(int b) { } public int C { get; set; } }", "ODIN006 The parameter 'b' of the constructor of 'A' has no member of the same name and type")]
    [InlineData("[Json] partial class A { public A(int b) { } public long B { get; set; } }", "ODIN006 The parameter 'b' of the constructor of 'A' has no member of the same name and type")]
    [InlineData("[Json] partial class A { public int B { get; set; } [JsonPropertyName(\"B\")] public int C { get; set; } }", "ODIN007 Two members of 'A' have the JSON name 'B'")]
    [InlineData("class B { [JsonInclude] private int X; } [Json] partial class A : B;", "ODIN008 'A.X' has [JsonInclude], but Odinson's code can't access it")]
    [InlineData("[Json] partial class A { [JsonIgnore] public required int X { get; set; } }", "ODIN011 'A.X' is required, so it can't be left out of what is read")]
    [InlineData("[Json] partial class A { [JsonIgnore(Condition = JsonIgnoreCondition.WhenReading)] public required int X { get; set; } }", "ODIN011 'A.X' is required, so it can't be left out of what is read")]
    [InlineData("[Json(DefaultIgnoreCondition = JsonIgnoreCondition.Always)] partial class A;", "ODIN021 'A' can't ignore its members always. Use another JsonIgnoreCondition.")]
    [InlineData("[Json, JsonIgnore] partial class A;", "ODIN021 'A' can't ignore its members always. Use another JsonIgnoreCondition.")]
    [InlineData("[Json, JsonIgnore(Condition = JsonIgnoreCondition.WhenReading)] partial class A { [JsonExtensionData] public Dictionary<string, Odinson.JsonAny>? X { get; set; } }", "ODIN014 'A.X' can't keep the members that its type doesn't know: the type ignores its members when writing or reading")]
    [InlineData("[Json, JsonConverter(typeof(string))] partial class A;", "ODIN004 [JsonConverter] on 'A' is not supported yet")]
    [InlineData("class X : JsonConverterAttribute; [Json] partial class A { [X] public int B { get; set; } }", "ODIN004 [X] on 'B' is not supported yet")]
    [InlineData("[Json] partial class A { [JsonConverter(typeof(JsonStringEnumConverter))] public List<DayOfWeek>? B { get; set; } }", "ODIN012 The converter 'JsonStringEnumConverter' of 'A.B' can't be used: it is for another type than System.Collections.Generic.List<System.DayOfWeek>?")]
    [InlineData("enum E { X } [Json] partial class A { [JsonConverter(typeof(JsonStringEnumConverter<E>))] public DayOfWeek B { get; set; } }", "ODIN012 The converter 'JsonStringEnumConverter' of 'A.B' can't be used: it is for another type than System.DayOfWeek")]
    [InlineData("class V() : JsonStringEnumConverter(JsonNamingPolicy.CamelCase); [Json] partial class A { [JsonConverter(typeof(V))] public DayOfWeek B { get; set; } }", "ODIN012 The converter 'V' of 'A.B' can't be used: it derives from System.Text.Json's JsonConverter, and Odinson calls static methods")]
    [InlineData("enum E { [JsonStringEnumMemberName(\" a\")] X } [Json(UseStringEnumConverter = true)] partial class A { public E B { get; set; } }", "ODIN012 The converter 'JsonStringEnumConverter' of 'A.B' can't be used: ' a' can't be the name of 'X'")]
    [InlineData("[JsonConverter(typeof(JsonStringEnumConverter<E>))] enum E { [JsonStringEnumMemberName(\" a\")] X } [Json] partial class A { public E B { get; set; } }", "ODIN012 The converter 'JsonStringEnumConverter' of 'A.B' can't be used: ' a' can't be the name of 'X'")]
    [InlineData("[JsonConverter(typeof(JsonStringEnumConverter<E>))] enum E { [JsonStringEnumMemberName(\"a \")] X } [Json] partial class A { public E B { get; set; } }", "ODIN012 The converter 'JsonStringEnumConverter' of 'A.B' can't be used: 'a ' can't be the name of 'X'")]
    [InlineData("[JsonConverter(typeof(JsonStringEnumConverter<E>))] enum E { [JsonStringEnumMemberName(\"\")] X } [Json] partial class A { public E B { get; set; } }", "ODIN012 The converter 'JsonStringEnumConverter' of 'A.B' can't be used: '' can't be the name of 'X'")]
    [InlineData("[JsonConverter(typeof(JsonStringEnumConverter<E>))] [Flags] enum E { [JsonStringEnumMemberName(\"a,b\")] X } [Json] partial class A { public E B { get; set; } }", "ODIN012 The converter 'JsonStringEnumConverter' of 'A.B' can't be used: 'a,b' can't be the name of 'X'")]
    [InlineData("[JsonConverter(typeof(string))] class C; [Json] partial class A { public List<C>? B { get; set; } }", "ODIN012 The converter 'String' of 'A.B' can't be used: it needs accessible methods 'static C Read(ref JsonReader reader)' and 'static void Write(ref JsonWriter writer, C value)'")]
    [InlineData("static class V { public static long Read(ref JsonReader r) => 0; public static void Write(ref JsonWriter w, int v) { } } [Json] partial class A { [JsonConverter(typeof(V))] public int B { get; set; } }", "ODIN012 The converter 'V' of 'A.B' can't be used: it needs accessible methods 'static int Read(ref JsonReader reader)' and 'static void Write(ref JsonWriter writer, int value)'")]
    [InlineData("static class V { static int Read(ref JsonReader r) => 0; public static void Write(ref JsonWriter w, int v) { } } [Json] partial class A { [JsonConverter(typeof(V))] public int B { get; set; } }", "ODIN012 The converter 'V' of 'A.B' can't be used: it needs accessible methods 'static int Read(ref JsonReader reader)' and 'static void Write(ref JsonWriter writer, int value)'")]
    [InlineData("static class V { public static int Read(JsonReader r) => 0; public static void Write(ref JsonWriter w, int v) { } } [Json] partial class A { [JsonConverter(typeof(V))] public int B { get; set; } }", "ODIN012 The converter 'V' of 'A.B' can't be used: it needs accessible methods 'static int Read(ref JsonReader reader)' and 'static void Write(ref JsonWriter writer, int value)'")]
    [InlineData("static class V { public static int Read(ref JsonReader r) => 0; public static int Write(ref JsonWriter w, int v) => 0; } [Json] partial class A { [JsonConverter(typeof(V))] public int B { get; set; } }", "ODIN012 The converter 'V' of 'A.B' can't be used: it needs accessible methods 'static int Read(ref JsonReader reader)' and 'static void Write(ref JsonWriter writer, int value)'")]
    public void AnUnsupportedTypeSaysWhy(string source, string message)
    {
        var compiled = new Compiled(source);

        Assert.Equal([message], compiled.Diagnostics);
        Assert.Empty(compiled.Result.GeneratedSources);
        Assert.Equal("Sample.cs", compiled.Result.Diagnostics.Single().Location.GetLineSpan().Path);
    }

    // Of a list, whose place is shown whatever is wrong.
    [Theory]
    [InlineData("[assembly: Json(typeof(P<>))] class P<T>;", "ODIN002 'P<>' can't have [Json]: it has no type arguments. List each type that you use, such as P<int>")]
    [InlineData("[assembly: Json(typeof(Dictionary<,>))]", "ODIN002 'Dictionary<,>' can't have [Json]: it has no type arguments. List each type that you use, such as Dictionary<int, int>")]
    [InlineData("[assembly: Json(typeof(A[]))] class A;", "ODIN002 'A[]' can't have [Json]: C# has no methods on an array's type. List the type of its elements and use its FromJsonArray, or list a List")]
    [InlineData("[assembly: Json(typeof((int A, int B)))]", "ODIN002 '(int A, int B)' can't have [Json]: it is a tuple")]
    [InlineData("[assembly: Json(typeof(string))]", "ODIN002 'string' can't have [Json]: it is a type of .NET. Members can have the usual ones without a list")]
    [InlineData("[assembly: Json(typeof(KeyValuePair<int, int>))]", "ODIN002 'KeyValuePair<int, int>' can't have [Json]: it is a type of .NET. Members can have the usual ones without a list")]
    [InlineData("[assembly: Json(typeof(Queue<int>))]", "ODIN002 'Queue<int>' can't have [Json]: it is a collection that Odinson doesn't know. It knows List, HashSet and Dictionary, and their interfaces")]
    [InlineData("[assembly: Json(typeof(L))] class L : List<int>;", "ODIN002 'L' can't have [Json]: it is a collection that Odinson doesn't know. It knows List, HashSet and Dictionary, and their interfaces")]
    [InlineData("[assembly: Json(typeof(E))] enum E;", "ODIN002 'E' can't have [Json]: it is an enum. Members can have one without a list")]
    [InlineData("[assembly: Json(typeof(I))] interface I;", "ODIN002 'I' can't have [Json]: it is neither a class nor a struct")]
    [InlineData("[assembly: Json(typeof(S))] static class S;", "ODIN002 'S' can't have [Json]: it is static")]
    [InlineData("[assembly: Json(typeof(S))] ref struct S;", "ODIN002 'S' can't have [Json]: it is a ref struct")]
    [InlineData("[assembly: Json(typeof(S))] abstract class S;", "ODIN002 'S' can't have [Json]: it is abstract and has no list of derived types")]
    [InlineData("[assembly: Json(typeof(B))] [JsonDerivedType(typeof(C))] class B; class C : B;", "ODIN002 'B' can't have [Json]: it has a list of derived types, which needs [Json] on the type itself")]
    [InlineData("[assembly: Json(typeof(P<object>))] class P<T> { public T? X { get; set; } }", "ODIN003 The type 'object?' of 'P.X' is not supported. Use JsonAny in place of 'object' for any JSON value, or a base type with [JsonDerivedType] if you know the types.")]
    [InlineData("[assembly: Json(typeof(P<B>))] class P<T> { public T? X { get; set; } } class B;", "ODIN003 The type 'B?' of 'P.X' is not supported. Mark 'B' with [Json], or leave the member out with [JsonIgnore].")]
    [InlineData("[assembly: Json(typeof(List<B>))] class B;", "ODIN003 The type 'B' of 'List<B>' is not supported. Mark 'B' with [Json].")]
    [InlineData("[assembly: Json(typeof(List<P<B>>))] class P<T>; class B;", "ODIN003 The type 'P<B>' of 'List<P<B>>' is not supported. List it with [assembly: Json(typeof(P<B>))].")]
    [InlineData("[assembly: Json(typeof(Dictionary<string, object>))]", "ODIN003 The type 'object' of 'Dictionary<string, object>' is not supported. Use JsonAny in place of 'object' for any JSON value, or a base type with [JsonDerivedType] if you know the types.")]
    [InlineData("[assembly: Json(typeof(List<Action>))]", "ODIN003 The type 'System.Action' of 'List<Action>' is not supported. Use a type of your own in its place, and mark it with [Json].")]
    [InlineData("[assembly: Json(typeof(A))] class A { private A() { } }", "ODIN005 'A' has no constructor that Odinson can choose. Give it one without parameters, or mark one with [JsonConstructor].")]
    [InlineData("[assembly: Json(typeof(A))] class A { [JsonConstructor] private A() { } }", "ODIN005 'A' has no constructor that Odinson can choose. Give it one without parameters, or mark one with [JsonConstructor].")]
    [InlineData("[assembly: Json(typeof(A))] class A { [JsonInclude] public int X { get; private set; } }", "ODIN008 'A.X' has [JsonInclude], but Odinson's code can't access it")]
    [InlineData("[assembly: Json(typeof(A), ReferenceHandler = JsonKnownReferenceHandler.Preserve)] class A;", "ODIN017 'A' can't use this ReferenceHandler. Odinson supports IgnoreCycles only. For Preserve, use System.Text.Json.")]
    [InlineData("[assembly: Json(typeof(List<int>), ReferenceHandler = JsonKnownReferenceHandler.Preserve)]", "ODIN017 'List<int>' can't use this ReferenceHandler. Odinson supports IgnoreCycles only. For Preserve, use System.Text.Json.")]
    [InlineData("[assembly: Json]", "ODIN018 [Json] can't be used like this: on an assembly, it must name a type, such as [assembly: Json(typeof(Page<Order>))]")]
    [InlineData("[Json(typeof(int))] partial class A;", "ODIN018 [Json] can't be used like this: on a type, it names no other type. Write [assembly: Json(typeof(...))] to list one, and [Json] to mark 'A'")]
    public void AnUnusableEntrySaysWhy(string source, string message) => AnUnsupportedTypeSaysWhy(source, message);

    // The type that is right keeps its code.
    [Theory]
    [InlineData("[assembly: Json(typeof(A))] [assembly: Json(typeof(A))] class A;", "ODIN002 'A' can't have [Json]: it is listed twice")]
    [InlineData("[assembly: Json(typeof(A))] [Json] partial class A;", "ODIN002 'A' can't have [Json]: it has [Json] itself, so it needs no place in the list")]
    [InlineData("[assembly: Json(typeof(B))] [Json] partial class A; class B : A;", "ODIN002 'B' can't have [Json]: its base 'A' has [Json], so calls would go to the base's methods. Mark the type itself with [Json]")]
    [InlineData("[assembly: Json(typeof(A))] class A { public static A? FromJson(string json) => null; }", "ODIN020 'A' has a 'FromJson' of its own, which is called in place of Odinson's")]
    [InlineData("[Json(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWriting)] partial class A;", "ODIN022 WhenWriting and WhenReading have no effect as the DefaultIgnoreCondition of 'A', as in System.Text.Json. Use [JsonIgnore] with them.")]
    [InlineData("[assembly: Json(typeof(A))] class B { internal string ToJson() => \"\"; } class A : B;", "ODIN020 'A' has a 'ToJson' of its own, which is called in place of Odinson's")]
    public void AnEntryBesideARightOneSaysWhy(string source, string message)
    {
        var compiled = new Compiled(source);

        Assert.Equal([message], compiled.Diagnostics);
        Assert.Contains(compiled.Result.GeneratedSources, static generated => generated.HintName.StartsWith('A'));
        Assert.DoesNotContain(compiled.Problems, static problem => problem.Severity == DiagnosticSeverity.Error && !problem.Id.StartsWith("ODIN", StringComparison.Ordinal));
    }

    // The compiler allows it since an assembly can have many.
    [Theory]
    [InlineData("[Json, Json] partial class A;")]
    [InlineData("[Json] partial class A; [Json] partial class A { public int X { get; set; } }")]
    public void TwiceOnATypeSaysSo(string source)
    {
        var compiled = new Compiled(source);

        Assert.Equal("ODIN018 [Json] can't be used like this: 'A' has it twice", Assert.Single(compiled.Diagnostics.Distinct()));
        Assert.Empty(compiled.Result.GeneratedSources);
    }

    [Fact]
    public void AListNeedsCSharp14()
    {
        var compiled = new Compiled("[assembly: Json(typeof(A))] class A;", LanguageVersion.CSharp13);

        Assert.Equal(["ODIN019 Listing a type with [assembly: Json(typeof(...))] needs C# 14 or later"], compiled.Diagnostics);
        Assert.Empty(compiled.Result.GeneratedSources);
        Assert.Empty(compiled.Problems);
    }

    [Theory]
    [InlineData("[assembly: Json(typeof(P<A>), ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles)] [Json] partial class A { public A? X { get; set; } } class P<T> { public T? Y { get; set; } }", "P<A>", "A")]
    [InlineData("[assembly: Json(typeof(P<int>))]" + Ignores + " partial class A { public P<int>? X { get; set; } } class P<T> { public P<T>? Y { get; set; } }", "A", "P")]
    [InlineData("[assembly: Json(typeof(List<A>), ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles)] [Json] partial class A { public A? X { get; set; } }", "List", "A")]
    public void AListedTypeThatHandlesCyclesDifferentlySaysWhich(string source, string container, string contained) =>
        Assert.StartsWith($"ODIN016 '{container.Split('<')[0]}' contains '{contained}'", Assert.Single(new Compiled(source).Diagnostics), StringComparison.Ordinal);

    // The other type in the list is fine and gets its code.
    [Theory]
    [InlineData("[Json] partial class B; [Json, JsonDerivedType(typeof(B), \"b\")] partial class A;", "ODIN015 The derived types of 'A' can't be used: 'B' doesn't derive from it")]
    [InlineData("class B : A; [Json, JsonDerivedType(typeof(B), \"b\")] partial class A;", "ODIN015 The derived types of 'A' can't be used: 'B' has no [Json]")]
    [InlineData("[Json] partial class B : A; [Json, JsonDerivedType(typeof(B), \"b\"), JsonDerivedType(typeof(B), 1)] partial class A;", "ODIN015 The derived types of 'A' can't be used: 'B' is listed twice")]
    [InlineData("[Json] partial class B : A; [Json, JsonDerivedType(typeof(B), \"b\"), JsonDerivedType(typeof(A), \"b\")] partial class A;", "ODIN015 The derived types of 'A' can't be used: two of them have the name 'b'")]
    [InlineData("[Json] partial class B : A; [Json, JsonDerivedType(typeof(B), \"b\\ud800\")] partial class A;", "ODIN015 The derived types of 'A' can't be used: the name of 'B' has half of a surrogate pair")]
    [InlineData("[Json] partial class B : A; [Json, JsonPolymorphic(TypeDiscriminatorPropertyName = \"k\\ud800\"), JsonDerivedType(typeof(B), \"b\")] partial class A;", "ODIN015 The derived types of 'A' can't be used: the name of the member that says the type has half of a surrogate pair")]
    [InlineData("[Json] partial class B : A; [Json, JsonPolymorphic(TypeDiscriminatorPropertyName = \"k\\udc00\"), JsonDerivedType(typeof(B), \"b\")] abstract partial class A;", "ODIN015 The derived types of 'A' can't be used: the name of the member that says the type has half of a surrogate pair")]
    [InlineData("[Json] partial class B : A; [Json, JsonPolymorphic(TypeDiscriminatorPropertyName = \"k\\ud800\"), JsonDerivedType(typeof(B))] partial class A;", "ODIN015 The derived types of 'A' can't be used: the name of the member that says the type has half of a surrogate pair")]
    [InlineData("[Json] partial class B : A { public int K { get; set; } } [Json, JsonPolymorphic(TypeDiscriminatorPropertyName = \"K\"), JsonDerivedType(typeof(B), \"b\")] partial class A;", "ODIN015 The derived types of 'B' can't be used: its member 'K' has the name of the one that says the type")]
    [InlineData("[Json] partial class B : A { [JsonIgnore] public new int K { get; set; } } [Json, JsonPolymorphic(TypeDiscriminatorPropertyName = \"K\"), JsonDerivedType(typeof(B), \"b\")] abstract partial class A { [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int K { get; set; } }", "ODIN015 The derived types of 'A' can't be used: its member 'K' has the name of the one that says the type")]
    public void AnUnusableListOfDerivedTypesSaysWhy(string source, string message)
    {
        var compiled = new Compiled(source);

        Assert.Equal([message], compiled.Diagnostics);
        Assert.Empty(compiled.Problems.Where(static problem => problem.Severity == DiagnosticSeverity.Error && !problem.Id.StartsWith("ODIN", StringComparison.Ordinal)));
    }

    private const string Ignores = "[Json(ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles)]";

    // Where the setting makes a difference, it is the same everywhere in a document.
    [Theory]
    [InlineData(Ignores + " partial class A { public List<B>? X { get; set; } } [Json] partial class B { public B? Y { get; set; } }", "A", "B")]
    [InlineData("[Json] partial class A { public Dictionary<int, B?[]>? X { get; set; } }" + Ignores + " partial class B { public B? Y { get; set; } }", "A", "B")]
    [InlineData(Ignores + " partial class A { public B? X { get; set; } } [Json] partial class B { public C? Y { get; set; } } [Json] partial class C { public C[]? Z { get; set; } }", "A", "B")]
    [InlineData(Ignores + " partial class A { public C? X { get; set; } } [Json, JsonDerivedType(typeof(C))] partial class B; [Json] partial class C : B { public B? Y { get; set; } }", "A", "C")]
    [InlineData(Ignores + " partial class C : B { public B? Y { get; set; } } [Json, JsonDerivedType(typeof(C))] partial class B;", "B", "C")]
    [InlineData(Ignores + " partial class A { public B X { get; set; } } [Json] partial struct B { public B[]? Y { get; set; } }", "A", "B")]
    [InlineData(Ignores + " partial class A { public B? X { get; set; } } [Json] partial class B { [JsonConverter(typeof(V))] public int[]? Y { get; set; } } static class V { public static int[]? Read(ref JsonReader r) => null; public static void Write(ref JsonWriter w, int[]? v) { } }", "A", "B")]
    public void TypesThatHandleCyclesDifferentlySayWhich(string source, string container, string contained) =>
        Assert.Contains($"ODIN016 '{container}' contains '{contained}', but only one of them has ReferenceHandler = IgnoreCycles in [Json]. It must be on both, or on neither.", new Compiled(source).Diagnostics);

    // Where no cycle is possible, or nothing is written, it makes none.
    [Theory]
    [InlineData(Ignores + " partial class A { public A? X { get; set; } public B? Y { get; set; } } [Json] partial class B { public int Z { get; set; } public Odinson.JsonAny J { get; set; } }")]
    [InlineData("[Json] partial class A { public B? X { get; set; } }" + Ignores + " partial class B { public C? Y { get; set; } public List<C>? Z { get; set; } } [Json] partial class C { public string? S { get; set; } }")]
    [InlineData(Ignores + " partial class A { [JsonIgnore] public B? X { get; set; } } [Json] partial class B { public B? Y { get; set; } }")]
    [InlineData(Ignores + " partial class A { [JsonIgnore(Condition = JsonIgnoreCondition.WhenWriting)] public B? X { get; set; } } [Json] partial class B { public B? Y { get; set; } }")]
    [InlineData(Ignores + " partial class A { public B? X { get; set; } } [Json] partial class B { [JsonIgnore] public B? Y { get; set; } }")]
    [InlineData(Ignores + " partial class A { public B? X { get; set; } } [Json, JsonDerivedType(typeof(B)), JsonDerivedType(typeof(C), \"c\")] partial class B; [Json] partial class C : B { public int Y { get; set; } }")]
    [InlineData("[Json(ReferenceHandler = JsonKnownReferenceHandler.Unspecified)] partial class A { public A? X { get; set; } }")]
    public void TypesWithoutCyclesFitAny(string source)
    {
        var compiled = new Compiled(source);

        Assert.Empty(compiled.Diagnostics);
        Assert.Empty(compiled.Problems);
    }

    [Fact]
    public void ATypeOfALibraryIsLookedAtToo() =>
        Assert.StartsWith("ODIN016 'A' contains 'B'", Assert.Single(Compiled.Against(
            "[Json] public partial class B { public B? Y { get; set; } }", Ignores + " partial class A { public B? X { get; set; } }").Diagnostics), StringComparison.Ordinal);

    [Fact]
    public void PreserveIsNotSupported() =>
        Assert.Equal(["ODIN017 'A' can't use this ReferenceHandler. Odinson supports IgnoreCycles only. For Preserve, use System.Text.Json."],
            new Compiled("[Json(ReferenceHandler = JsonKnownReferenceHandler.Preserve)] partial class A;").Diagnostics);

    // What the setting costs is in the types that have it and can hold a cycle.
    [Fact]
    public void OnlyTypesThatIgnoreCyclesLookForThem()
    {
        const string Source = " partial class A { public int X { get; set; } public List<string>? Y { get; set; } }";
        Assert.Equal(CodeOf("[Json]" + Source), CodeOf(Ignores + Source));
        Assert.DoesNotContain("UnlessOpen", CodeOf("[Json] partial class A { public List<A>? X { get; set; } }"), StringComparison.Ordinal);

        string code = CodeOf(Ignores + " partial class A { public List<A>? X { get; set; } public List<int>? Y { get; set; } }");
        Assert.Contains("PutStartUnlessOpen((byte)'{', this)", code, StringComparison.Ordinal);
        Assert.Contains("PutStartUnlessOpen((byte)'[', values)", code, StringComparison.Ordinal);
        Assert.Contains("PutCollectionStart((byte)'[')", code, StringComparison.Ordinal);

        // A struct would be boxed for it.
        Assert.DoesNotContain(", this)", CodeOf(Ignores + " partial struct A { public List<A>? X { get; set; } }"), StringComparison.Ordinal);

        static string CodeOf(string source) => new Compiled(source).Result.GeneratedSources.Single().SourceText.ToString();
    }

    // The library has members that need C# 14. A program that doesn't use them must not notice.
    [Fact]
    public void AProjectOnCSharp13Compiles()
    {
        const string Source = """
            using Odinson;
            byte[] json = "{\"B\":1}"u8.ToArray();
            A? a = A.FromJson(json);
            bool isRead = JsonExtensions.TryFromJson(json, out A? same);
            bool isTextRead = JsonExtensions.TryFromJson("{\"B\":1}", out A? third, out JsonError _, out int _);
            return isRead && isTextRead && a!.ToJson() == same!.ToJson() && a.ToJson() == third!.ToJson() ? 0 : 1;
            [Json] public partial class A { public int B { get; set; } }
            """;
        var compiled = new Compiled(Source, LanguageVersion.CSharp13);
        Assert.Empty(compiled.Problems);
        Assert.Equal(0, compiled.Load().EntryPoint!.Invoke(null, [Array.Empty<string>()]));
    }

    [Fact]
    public void AnOldLanguageVersionSaysSo() =>
        Assert.Equal(["ODIN010 Odinson needs C# 13 or later"], new Compiled("[Json] partial class A;", LanguageVersion.CSharp12).Diagnostics);

    [Fact]
    public void AMemberThatIsOnlyWrittenSaysSo()
    {
        var compiled = new Compiled("[Json] partial class A { public List<int> X { get; } = []; public int Y => 1; }");

        Assert.Equal(["ODIN009 'A.X' has no setter, so it is written but not read. Give it one, or say so with [JsonIgnore]."], compiled.Diagnostics);
        Assert.Single(compiled.Result.GeneratedSources);
    }

    [Theory]
    [InlineData("[Json] partial class A;")]
    [InlineData("namespace N.@class { [Json] partial class @event { public int @int { get; set; } public int Int { get; init; } } }")]
    [InlineData("partial interface I { [Json] partial struct A { public int X { get; set; } } }")]
    [InlineData("partial record R { partial record struct S { [Json] partial record A(int Result, int Reader, string Name, bool More); } }")]
    [InlineData("[Json] partial record A(int X); [Json] partial record B(int X, int Y) : A(X);")]
    [InlineData("class B { public int X { get; set; } } [Json] partial class A : B { public new string? X { get; set; } }")]
    [InlineData("[Json] partial class A { public List<string>? X { get; set; } public List<string?>? Y { get; set; } public IList<string>? Z { get; set; } }")]
    [InlineData("namespace X { [Json] partial class T; } namespace Y { [Json] partial class T; [Json] partial class A { public List<T>? P { get; set; } public List<X.T>? Q { get; set; } } }")]
    [InlineData("[Json] partial class A { public int Json { get; set; } public int System { get; set; } public int Odinson { get; set; } public int values { get; set; } public int Values { get; set; } }")]
    [InlineData("[Json] partial record A(string S = \"\\\"\\n\", char C = '\\'', double D = double.NaN, float F = 1.5f, decimal M = 2.50m, DayOfWeek E = DayOfWeek.Friday, int? N = 3, long L = long.MinValue, bool B = true, Guid G = default);")]
    [InlineData("[Json] partial class A { public ISet<int>? X { get; set; } public IReadOnlySet<int>? Y { get; set; } public ICollection<int>? Z { get; set; } public IDictionary<ulong, int>? D { get; set; } }")]
    [InlineData("[Json] partial class A { [JsonIgnore] public object? X { get; set; } public static object? Y { get; set; } public int this[int i] => i; public event Action? E; }")]
    [InlineData("[Json] sealed partial class A { [JsonInclude] private int X; [JsonInclude] internal int Y { get; private set; } }")]
    [InlineData("[Obsolete] class O; [Json] partial class A { [Obsolete] public int X { get; set; } }")]
    [InlineData("[Json] readonly partial struct A { public int X { get; init; } }")]
    [InlineData("[Json] partial class B : A; [Json, JsonPolymorphic(TypeDiscriminatorPropertyName = \"k\\ud83d\\ude00\"), JsonDerivedType(typeof(B), \"b\")] partial class A;")]
    [InlineData("[Json] partial class A { [JsonPropertyName(\"a\\ud83d\\ude00\")] public int X { get; set; } }")]
    [InlineData("[Json] partial record A(string X = \"a\\ud800\", char Y = '\\ud800');")]
    public void TheGeneratedCodeCompiles(string source)
    {
        var compiled = new Compiled(source);

        Assert.Empty(compiled.Diagnostics);
        Assert.Empty(compiled.Problems.Where(static problem => problem.Id != "CS0067"));
    }

    // C# already rejects [Json] on interfaces, enums and delegates with CS0592; the generator adds no messages or broken code.
    [Theory]
    [InlineData("[Json] partial interface I;")]
    [InlineData("[Json, JsonPolymorphic(UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor), JsonDerivedType(typeof(I), \"i\")] partial interface I;")]
    [InlineData("[Json] enum E;")]
    [InlineData("[Json] delegate void D();")]
    public void MisplacedTargetsLeaveOnlyCompilerError(string source)
    {
        var compiled = new Compiled(source);

        Assert.Empty(compiled.Diagnostics);
        Assert.Empty(compiled.Result.GeneratedSources);
        Assert.Equal(["CS0592"], compiled.Problems.Select(static problem => problem.Id));
    }

    // Such a struct is an error of C#'s own, and the generator runs while it is written.
    [Theory]
    [InlineData("[Json] public partial struct Loop { public int Number { get; set; } public Loop Next { get; set; } }")]
    [InlineData("[Json] public partial struct Loop { public int Number { get; set; } private Grow<int> _next; } public struct Grow<T> { public Grow<Grow<T>> Next; }")]
    public void AStructThatContainsItselfIsLeftToTheCompiler(string type)
    {
        var compiled = new Compiled(type + " [Json] public partial class Holder { public List<Loop>? List { get; set; } public Loop[]? Array { get; set; } }");

        Assert.Contains(compiled.Problems, static problem => problem.Id == "CS0523");
    }
}
