using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Odinson.Tests.Generation;

namespace Odinson.Tests.Documentation;

// The pages can't promise what isn't so: their programs are compiled and run.
[Collection(nameof(DocumentationTests))]
public sealed partial class DocumentationTests
{
    // What the short pieces of code on the front pages leave out.
    private const string Given = """
        global using static Given;
        global using Shop;
        internal static class Given
        {
            public static readonly byte[] utf8Bytes = "{}"u8.ToArray();
            public static readonly System.IO.Stream stream = System.IO.Stream.Null;
            public static readonly System.Buffers.ArrayBufferWriter<byte> buffer = new();
        }

        // A program's own types of these names come first.
        namespace Shop
        {
            public class Page<T>;
            public class Order;
        }
        """;

    private static readonly string Root = FindRoot();

    public static TheoryData<string> Pages => [.. AllPages.Select(static path => Path.GetRelativePath(Root, path).Replace('\\', '/'))];

    private static IEnumerable<string> AllPages => Directory.GetFiles(Path.Combine(Root, "docs"), "*.md").Append(Path.Combine(Root, "README.md")).Order(StringComparer.Ordinal);

    [Theory]
    [MemberData(nameof(Pages))]
    public void EveryPieceOfCodeDoesWhatThePageSays(string page)
    {
        CodeBlock[] blocks = [.. CodeBlock.In(Path.Combine(Root, page)).Where(static block => !block.NeedsClosedClasses)];
        foreach (CodeBlock block in blocks)
        {
            if (block.IsGenerated)
                Assert.Contains(block.Code, GeneratedFor(blocks[0]), StringComparison.Ordinal);
            else if (block.File is not null)
                Assert.Contains(block.Code, File.ReadAllText(Path.Combine(Root, block.File)).ReplaceLineEndings("\n"), StringComparison.Ordinal);
            else if (block.Output is null)
                AssertCompiles(block);
            else
                AssertPrints(block);
        }
    }

    [Fact]
    public void EveryMessageIsExplained()
    {
        string page = File.ReadAllText(Path.Combine(Root, "docs/reference.md"));
        IEnumerable<string> messages = typeof(Generator.OdinsonGenerator).Assembly.GetType("Odinson.Generator.Diagnostics")!
            .GetFields().Select(static field => ((DiagnosticDescriptor)field.GetValue(null)!).Id);

        Assert.All(messages, id => Assert.Contains($"\n| {id} | ", page.ReplaceLineEndings("\n"), StringComparison.Ordinal));
    }

    [Fact]
    public void EveryMethodIsListed()
    {
        string page = File.ReadAllText(Path.Combine(Root, "docs/reference.md"));
        IEnumerable<string> methods = typeof(Generation.Order).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(static method => method.Name.Contains("Json", StringComparison.Ordinal) && !method.GetParameters().Any(static parameter => parameter.ParameterType.IsByRef && parameter.ParameterType.GetElementType()!.Namespace == nameof(Odinson)))
            .Select(static method => $"{method.Name}({string.Join(", ", method.GetParameters().Select(Shown))})");

        Assert.All(methods, method => Assert.Contains(method, page, StringComparison.Ordinal));
    }

    [Fact]
    public void EveryLinkLeadsSomewhere()
    {
        foreach (string path in AllPages)
        {
            foreach (Match link in Link().Matches(File.ReadAllText(path)))
            {
                string target = link.Groups[1].Value;
                string file = target.Length == 0 ? path : Path.Combine(Path.GetDirectoryName(path)!, target);
                Assert.True(Path.Exists(file), $"{path}: {link.Value}");
                if (link.Groups[2].Success)
                    Assert.Contains(link.Groups[2].Value, File.ReadLines(file).Where(static line => line.StartsWith('#')).Select(Anchor));
            }
        }
    }

    // Local links only: a file, a heading, or both.
    [GeneratedRegex(@"\]\((?!https?:)([^)#]*)(?:#([^)]+))?\)")]
    private static partial Regex Link();

    // As GitHub makes it from a heading.
    private static string Anchor(string heading) =>
        string.Concat(heading.TrimStart('#').Trim().ToLowerInvariant().Where(static c => char.IsLetterOrDigit(c) || c is ' ' or '-')).Replace(' ', '-');

    private static string Shown(ParameterInfo parameter)
    {
        Type type = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType()! : parameter.ParameterType;
        string modifier = parameter.IsOut ? "out " : parameter.IsIn ? "in " : "";
        return $"{modifier}{Shown(type)} {parameter.Name}{(parameter.HasDefaultValue ? " = default" : "")}";
    }

    private static string Shown(Type type) => type switch
    {
        { IsGenericType: true } => $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(Shown))}>",
        _ when type == typeof(byte) => "byte",
        _ when type == typeof(int) => "int",
        _ when type == typeof(string) => "string",
        _ when type == typeof(Generation.Order) => "Order?",
        _ => type.Name,
    };

    // A short piece may show the type before its use, or only the type. A program has the statements first, and has some.
    private static void AssertCompiles(CodeBlock block) =>
        Assert.Empty(Compile(block).Problems.Where(static problem => problem.Severity == DiagnosticSeverity.Error && problem.Id is not ("CS8803" or "CS5001")).Select(problem => $"{block}: {problem}"));

    private static void AssertPrints(CodeBlock block)
    {
        string printed = Run(block);
        Assert.True(block.Output == printed, $"{block} prints:\n{printed}");
    }

    private static Compiled Compile(CodeBlock block) => new(block.Code, Given);

    // Without the namespaces and the indentation that the type gives its members.
    private static string GeneratedFor(CodeBlock block)
    {
        string source = Compile(block).Result.GeneratedSources.Single().SourceText.ToString().ReplaceLineEndings("\n");
        return Namespaces().Replace(source, string.Empty).Replace("\n    ", "\n", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"global::(?:\w+\.)*")]
    private static partial Regex Namespaces();

    // What the program prints or, if it doesn't compile, the errors.
    private static string Run(CodeBlock block)
    {
        Compiled compiled = Compile(block);
        if (compiled.Diagnostics.Any())
            return string.Join('\n', compiled.Diagnostics.Select(static message => $"error {message[..7]}: {message[8..]}"));

        TextWriter console = Console.Out;
        using var printed = new StringWriter { NewLine = "\n" };
        Console.SetOut(printed);
        try
        {
            MethodInfo main = compiled.Load().EntryPoint!;
            main.Invoke(null, main.GetParameters().Length == 0 ? null : [Array.Empty<string>()]);
        }
        finally
        {
            Console.SetOut(console);
        }

        // System.Text.Json ends the lines of indented JSON as the system does.
        return printed.ToString().ReplaceLineEndings("\n").TrimEnd('\n');
    }

    // The folder above the tests' output that has the pages. A build in CI leaves no real path in CallerFilePath.
    private static string FindRoot()
    {
        for (string? folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (File.Exists(Path.Combine(folder, "docs", "usage.md")))
                return folder;
        }

        throw new DirectoryNotFoundException("The documentation is not above " + AppContext.BaseDirectory);
    }
}

// They take the console, so nothing else may run beside them.
[CollectionDefinition(nameof(DocumentationTests), DisableParallelization = true)]
public sealed class DocumentationCollection;
