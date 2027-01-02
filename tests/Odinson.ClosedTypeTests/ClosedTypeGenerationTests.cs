using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Odinson.Generator;
using Odinson.Tests.Documentation;

namespace Odinson.ClosedTypeTests;

public sealed class ClosedTypeGenerationTests
{
    private const string Usings = """
        global using System;
        global using System.Text.Json.Serialization;
        global using JsonAttribute = Odinson.JsonAttribute;
        """;

    private const string Inferred = "[JsonPolymorphic(InferClosedTypePolymorphism = true)] ";

    private static readonly CSharpParseOptions s_options = new(LanguageVersion.Preview);

    [Fact]
    public void TheCodeIsThatOfTheSameListWrittenByHand()
    {
        const string Types = """
            closed partial record A { public int X { get; set; } }
            [Json] partial record B : A { public A? Y { get; set; } }
            closed record C : A;
            [Json] partial record D : C;
            """;

        Driver inferred = new($"[Json] {Inferred}{Types}"), listed = new($"""[Json] [JsonDerivedType(typeof(B), "B")] [JsonDerivedType(typeof(D), "D")] {Types}""");

        Assert.Empty(inferred.Diagnostics);
        Assert.Equal(listed.Sources, inferred.Sources);
        Assert.Contains(inferred.Sources, static source => source.Contains("B.ReadJsonMembers", StringComparison.Ordinal));
    }

    [Fact]
    public void WithoutTheSwitchNothingIsFound() =>
        Assert.Equal(["ODIN002 'A' can't have [Json]: it is abstract and has no list of derived types"], new Driver("[Json] closed partial record A; [Json] partial record B : A;").Diagnostics);

    [Theory]
    [InlineData("abstract partial record A; [Json] partial record B : A;", "it isn't closed, so others could derive from it. Declare it closed, or list its derived types with [JsonDerivedType]")]
    [InlineData("closed partial record A;", "nothing derives from it")]
    [InlineData("closed partial record A; record B : A;", "'B' has no [Json]")]
    [InlineData("closed partial record A; record B : A; [Json] partial record C : A; closed record D : A; record E : D;", "'B', 'E' have no [Json]")]
    [InlineData("closed partial record A; file record B : A;", "'B' has no [Json]")]
    [InlineData("closed partial record A; [Json] abstract partial record B : A;", "'B' is abstract")]
    [InlineData("closed partial record A; partial class X { [Json] public partial record B : A; } partial class Y { [Json] public partial record B : A; }", "two of them have the name 'B'")]
    [InlineData("closed partial record A { [Json] protected partial record B : A; }", "'B' is less accessible than it is")]
    [InlineData("closed partial record A; [Json] [JsonPolymorphic(UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor)] [JsonDerivedType(typeof(C), \"C\")] abstract partial record B : A; [Json] partial record C : B;", "'B' is abstract")]
    public void WhatCannotBeUsedIsSaid(string types, string problem) =>
        Assert.Contains($"ODIN015 The derived types of 'A' can't be used: {problem}", new Driver($"[Json] {Inferred}{types}").Diagnostics);

    [Fact]
    public void AListTakesThePlaceOfTheSearch()
    {
        var driver = new Driver($"""[Json] {Inferred}[JsonDerivedType(typeof(B), "one")] closed partial record A; [Json] partial record B : A; [Json] partial record C : A;""");

        Assert.Equal(["ODIN024 InferClosedTypePolymorphism has no effect on 'A', as its [JsonDerivedType] attributes say which derived types it has"], driver.Diagnostics);
        Assert.DoesNotContain(driver.Sources, static source => source.Contains("C.ReadJsonMembers", StringComparison.Ordinal));
    }

    // Found however the base is written.
    [Theory]
    [InlineData("namespace N { [Json] partial record B : global::A; }")]
    [InlineData("namespace N.M { using Z = A; partial class O { [Json] public partial record B : Z; } }")]
    [InlineData("namespace @class.@in { namespace @new { [Json] partial record @B : @A; } }")]
    [InlineData("interface I; [Json] partial record B : A, I; partial record B : I;")]
    public void TheBaseCanBeWrittenInAnyWay(string type)
    {
        var driver = new Driver($"[Json] {Inferred}closed partial record A; {type}");

        Assert.Empty(driver.Diagnostics);
        Assert.Contains(driver.Sources, static source => source.Contains("B.ReadJsonMembers", StringComparison.Ordinal));
    }

    [Fact]
    public void AnotherClassOfTheSameNameIsNone()
    {
        var driver = new Driver($"[Json] {Inferred}closed partial record A; [Json] partial record B : A; namespace N {{ record A; record C : A; }}");

        Assert.Empty(driver.Diagnostics);
    }

    // An editor asks at every key.
    [Fact]
    public void AnEditElsewhereWritesNothingAgain()
    {
        var driver = new Driver($"[Json] {Inferred}closed partial record A; [Json] partial record B : A;");
        driver.Add("class Other { void M() { } } class More : Other;");
        Assert.All(driver.Result.TrackedSteps["Closed"].SelectMany(static step => step.Outputs), static output => Assert.Equal(IncrementalStepRunReason.Unchanged, output.Reason));

        driver.Add("[Json] partial record C : A;");
        Assert.Empty(driver.Diagnostics);
        Assert.Contains(driver.Sources, static source => source.Contains("C.ReadJsonMembers", StringComparison.Ordinal));
    }

    // The type around it has another setting for cycles, so the derived types are asked for from there too.
    [Fact]
    public void ACycleThroughADerivedTypeIsSeen()
    {
        var driver = new Driver($$"""
            [Json(ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles)] partial class Root { public A? X { get; set; } }
            [Json] {{Inferred}}closed partial record A;
            [Json] partial record B : A { public A? Next { get; set; } }
            """);

        Assert.Equal(["ODIN016 'Root' contains 'A', but only one of them has ReferenceHandler = IgnoreCycles in [Json]. It must be on both, or on neither."], driver.Diagnostics);
    }

    // A library says in its metadata which types they are.
    [Fact]
    public void ACycleThroughATypeOfALibraryIsSeen()
    {
        var library = new Driver($$"""
            [Json] {{Inferred}}public closed partial record A;
            [Json] public partial record B : A { public A? Next { get; set; } }
            """);
        var driver = new Driver("[Json(ReferenceHandler = JsonKnownReferenceHandler.IgnoreCycles)] partial class Root { public A? X { get; set; } }", library.ToReference());

        Assert.Equal(["ODIN016 'Root' contains 'A', but only one of them has ReferenceHandler = IgnoreCycles in [Json]. It must be on both, or on neither."], driver.Diagnostics);
    }

    [Fact]
    public void TheClosedClassCanBeInANamespaceNamedLikeAKeyword()
    {
        var driver = new Driver($"namespace @class {{ [Json] {Inferred}closed partial record @event; [Json] partial record B : @event; }}");

        Assert.Empty(driver.Diagnostics);
        Assert.Equal(2, driver.Sources.Length);
    }

    // The other pieces of the page are run by the tests in C# 14.
    [Fact]
    public void ThePageSaysWhatIsSo()
    {
        CodeBlock block = CodeBlock.In(Path.Combine(AppContext.BaseDirectory, "usage.md")).Single(static block => block.NeedsClosedClasses);

        Assert.Equal(block.Output, new Driver(block.Code, OutputKind.ConsoleApplication).Print());
    }

    private sealed class Driver
    {
        private static readonly ImmutableArray<MetadataReference> s_references =
        [
            .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Where(static path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(path) == "Odinson.dll")
                .Select(static path => MetadataReference.CreateFromFile(path)),
        ];

        private CSharpCompilation _compilation;
        private GeneratorDriver _driver;
        private Compilation? _output;

        public Driver(string source, params MetadataReference[] libraries)
            : this(source, OutputKind.DynamicallyLinkedLibrary, libraries)
        {
        }

        public Driver(string source, OutputKind kind, params MetadataReference[] libraries)
        {
            _compilation = CSharpCompilation.Create("Sample", [Parse(Usings), Parse(source)], s_references.AddRange(libraries), new CSharpCompilationOptions(kind, nullableContextOptions: NullableContextOptions.Enable));
            _driver = CSharpGeneratorDriver.Create([new OdinsonGenerator().AsSourceGenerator()], parseOptions: s_options, driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
            Run();
        }

        public GeneratorRunResult Result => _driver.GetRunResult().Results.Single();

        public IEnumerable<string> Diagnostics => Result.Diagnostics.Select(static diagnostic => $"{diagnostic.Id} {diagnostic.GetMessage()}");

        public string[] Sources => [.. Result.GeneratedSources.OrderBy(static source => source.HintName, StringComparer.Ordinal).Select(static source => source.SourceText.ToString())];

        public MetadataReference ToReference() => MetadataReference.CreateFromImage(Emit());

        public string Print()
        {
            TextWriter console = Console.Out;
            using var printed = new StringWriter { NewLine = "\n" };
            Console.SetOut(printed);
            try
            {
                Assembly.Load(Emit()).EntryPoint!.Invoke(null, [Array.Empty<string>()]);
            }
            finally
            {
                Console.SetOut(console);
            }

            return printed.ToString().TrimEnd('\n');
        }

        public void Add(string source)
        {
            _compilation = _compilation.AddSyntaxTrees(Parse(source));
            Run();
        }

        private byte[] Emit()
        {
            var image = new MemoryStream();
            Assert.Empty(_output!.Emit(image).Diagnostics.Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
            return image.ToArray();
        }

        private static SyntaxTree Parse(string source) => CSharpSyntaxTree.ParseText(source, s_options);

        // Where the generator has no objection, the compiler has none either.
        private void Run()
        {
            _driver = _driver.RunGeneratorsAndUpdateCompilation(_compilation, out Compilation output, out _);
            _output = output;
            Assert.Null(Result.Exception);
            if (Result.Diagnostics.IsEmpty)
                Assert.DoesNotContain(output.GetDiagnostics(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        }
    }
}
