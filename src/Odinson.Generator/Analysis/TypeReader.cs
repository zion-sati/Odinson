using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Odinson.Generator.Model;

namespace Odinson.Generator.Analysis;

// Turns a [Json] type into its model, or into diagnostics that say why not. The entry is the attribute of a listed type.
internal sealed class TypeReader(Compilation compilation, CancellationToken cancellation, AttributeData? entry = null, ClosedTypes? closedTypes = null)
{
    private readonly TypeList _list = TypeList.Of(compilation);
    private readonly List<DiagnosticModel> _diagnostics = [];

    // The [Json] types in the members that are written.
    private readonly HashSet<ITypeSymbol> _contained = new(SymbolEqualityComparer.Default);

    public GenerationResult Read(INamedTypeSymbol type)
    {
        CheckPlace(type);
        CheckType(type);
        return Finish(type);
    }

    // The entry's type.
    public GenerationResult ReadEntry()
    {
        if (entry is null || TypeList.TypeOf(entry) is not { } type)
        {
            // If there is an argument, it is no type that the compiler knows, and the compiler says so.
            if (entry is { ConstructorArguments.IsEmpty: true })
                _diagnostics.Add(DiagnosticModel.Create(Diagnostics.Misplaced, LocationOf(entry), "on an assembly, it must name a type, such as [assembly: Json(typeof(Page<Order>))]"));
            return Finish((TypeModel?)null);
        }

        if (((CSharpCompilation)compilation).LanguageVersion < LanguageVersion.CSharp14)
            Report(Diagnostics.OldLanguageForList, type);
        var checker = new ListedTypeChecker(compilation, _list);
        if (checker.FindProblem(entry, type) is { } problem)
            Report(Diagnostics.UnsupportedType, type, NameOf(type), problem);
        if (HasErrors)
            return Finish((TypeModel?)null);

        var named = (INamedTypeSymbol)type;
        if (ValueClassifier.IsKnownCollection(named))
            return Finish(CreateCollection(named));
        CheckType(named);
        foreach (string method in checker.FindOwnMethods(named))
            Report(Diagnostics.OwnMethod, type, NameOf(type), method);
        return Finish(named);
    }

    private GenerationResult Finish(INamedTypeSymbol type) => Finish(HasErrors ? null : CreateModel(type));

    private GenerationResult Finish(TypeModel? model) => new(HasErrors ? null : model, new EquatableArray<DiagnosticModel>([.. _diagnostics]));

    private TypeModel? CreateCollection(INamedTypeSymbol type)
    {
        var settings = new JsonSettings(type, _list);
        var classifier = new ValueClassifier(new ConverterReader(compilation, User(type)), _list, settings.UseStringEnumConverter);
        if (settings.ReferenceHandler is not (CycleReader.Unspecified or CycleReader.IgnoreCycles))
            Report(Diagnostics.UnsupportedReferenceHandler, type, NameOf(type));
        if (classifier.Classify(type, new JsonAttributes(type)) is not { } collection)
        {
            ITypeSymbol unsupported = classifier.Unsupported ?? type;
            Report(Diagnostics.UnsupportedMember, type, NameOf(type), unsupported.ToDisplayString(), UnsupportedTypeAdvice.ForElement(unsupported, compilation.Assembly));
            return null;
        }

        ReportMix(type, settings.ReferenceHandler, classifier.JsonTypes);
        string extensions = _list.ClassNameOf(type)!;
        return new TypeModel(SymbolNames.Of(type), $"{extensions}.g.cs", type.IsValueType)
        {
            Extensions = extensions,
            Collection = collection,
            UsesRelaxedEscaping = settings.UseRelaxedEscaping,
            IgnoresCycles = settings.ReferenceHandler == CycleReader.IgnoreCycles && collection.CanHoldObjects,
        };
    }

    private bool HasErrors => _diagnostics.Any(static diagnostic => Diagnostics.Find(diagnostic.Id).DefaultSeverity == DiagnosticSeverity.Error);

    private void CheckPlace(INamedTypeSymbol type)
    {
        AttributeData[] attributes = [.. type.GetAttributes().Where(TypeList.IsJsonAttribute)];
        if (attributes.Length > 1)
            Report(Diagnostics.Misplaced, type, $"'{type.Name}' has it twice");
        else if (!attributes[0].ConstructorArguments.IsEmpty)
            Report(Diagnostics.Misplaced, type, $"on a type, it names no other type. Write [assembly: Json(typeof(...))] to list one, and [Json] to mark '{type.Name}'");
    }

    private void CheckType(INamedTypeSymbol type)
    {
        if (((CSharpCompilation)compilation).LanguageVersion < LanguageVersion.CSharp13)
            Report(Diagnostics.OldLanguage, type);

        string? reason = type switch
        {
            { IsStatic: true } => "it is static",
            { IsAbstract: true } when !DerivedTypesReader.HasList(type) => "it is abstract and has no list of derived types",
            { IsRefLikeType: true } => "it is a ref struct",
            { IsFileLocal: true } => "it is local to its file",
            _ when entry is null && Outward(type).Any(static level => level.IsGenericType) =>
                "it is generic, or inside a generic type. List each one that you use instead, such as [assembly: Json(typeof(Page<Order>))]",
            _ when ValueClassifier.IsCollection(type) => "it is a collection",
            _ => null,
        };
        if (reason is not null)
            Report(Diagnostics.UnsupportedType, type, type.Name, reason);

        foreach (INamedTypeSymbol level in entry is null ? Outward(type) : [])
        {
            if (!Declarations(level).Any(static declaration => declaration.Modifiers.Any(SyntaxKind.PartialKeyword)))
                Report(Diagnostics.NotPartial, level, level.Name);
        }

        var attributes = new JsonAttributes(type);
        CheckAttributes(type, attributes);
        if (attributes.Has("JsonConverter"))
            Report(Diagnostics.UnsupportedAttribute, type, type.Name, "JsonConverter");
    }

    private TypeModel CreateModel(INamedTypeSymbol type)
    {
        var attributes = new JsonAttributes(type);
        IMethodSymbol? constructor = ConstructorSelector.Select(type);
        if ((constructor is null || !compilation.IsSymbolAccessibleWithin(constructor, User(type))) && !type.IsAbstract)
            Report(Diagnostics.NoConstructor, type, type.Name);

        var settings = new JsonSettings(type, _list);
        if (settings.ReferenceHandler is not (CycleReader.Unspecified or CycleReader.IgnoreCycles))
            Report(Diagnostics.UnsupportedReferenceHandler, type, type.Name);
        var members = new List<(int Order, MemberModel Member)>();
        var unread = new List<string>();
        int condition = JsonIgnoreConditions.OfType(attributes, settings);
        CheckCondition(type, attributes, settings);
        var extra = new ExtraMemberReader(attributes, condition);
        var bound = new HashSet<IParameterSymbol>(SymbolEqualityComparer.Default);
        foreach (FoundMember found in new MemberFinder(compilation, type, User(type)).Find())
        {
            cancellation.ThrowIfCancellationRequested();
            IParameterSymbol? parameter = constructor?.Parameters.FirstOrDefault(parameter => IsFor(parameter, found));
            if (parameter is not null)
                bound.Add(parameter);
            if (ExtraMemberReader.IsMarked(found))
            {
                if (extra.Read(found, isParameter: parameter is not null) is { } problem)
                    Report(Diagnostics.UnusableExtraMembers, found.Symbol, $"{type.Name}.{found.Symbol.Name}", problem);
                continue;
            }

            // Also of a member that is ignored: it is one of the names that the type knows.
            if (!UnicodeText.IsWhole(NameOf(found, settings)))
                Report(Diagnostics.HalfACharacter, found.Symbol, $"{type.Name}.{found.Symbol.Name}");
            MemberModel? member = CreateMember(type, attributes, found, parameter, settings, condition);
            if (member is not null)
                members.Add((found.Attributes.Argument<int>("JsonPropertyOrder"), member));
            if (member is null or { Read: ReadMode.None })
                unread.Add(NameOf(found, settings));
        }

        foreach (IParameterSymbol parameter in constructor?.Parameters.Where(parameter => !bound.Contains(parameter)) ?? [])
            Report(Diagnostics.UnboundParameter, parameter, type.Name, parameter.Name);
        StringComparer comparer = settings.PropertyNameCaseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        foreach (IGrouping<string, string> same in members.Select(static item => item.Member.JsonName).GroupBy(static name => name, comparer).Where(static group => group.Count() > 1))
            Report(Diagnostics.SameName, type, type.Name, string.Join("' and '", same.Distinct()));
        foreach (string name in DerivedTypesReader.MemberNames(type).Where(name => members.Any(item => item.Member.JsonName == name)))
            Report(Diagnostics.UnusableDerivedTypes, type, type.Name, $"its member '{name}' has the name of the one that says the type");

        var derived = new DerivedTypesReader(type, attributes, () => closedTypes ?? ClosedTypes.Of(compilation));
        DerivedTypesModel? derivedTypes = derived.Read();
        if (derived.Problem is { } trouble)
            Report(Diagnostics.UnusableDerivedTypes, type, type.Name, trouble);

        if (ClosedTypes.IsAskedFor(type) && !DerivedTypesReader.InfersList(type))
            Report(Diagnostics.IdleInference, type, type.Name);

        ReportMix(type, settings.ReferenceHandler, _contained.Concat(derived.JsonTypes));

        INamedTypeSymbol[] listedBases = [.. Bases(type).Where(level => ValueClassifier.HasJsonAttribute(level) && DerivedTypesReader.IsListed(level) && ShowsInternals(level))];
        string? extensions = entry is null ? null : _list.ClassNameOf(type);
        return new TypeModel(SymbolNames.Of(type), extensions is null ? $"{FileName(type)}.Json.g.cs" : $"{extensions}.g.cs", type.IsValueType)
        {
            Extensions = extensions,
            Namespace = entry is not null || type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat),
            Declarations = entry is not null ? default : new EquatableArray<string>([.. Outward(type).Reverse().Select(Declare)]),
            Members = new EquatableArray<MemberModel>([.. members.OrderBy(static item => item.Order).Select(static item => item.Member)]),
            HasConstructorParameters = constructor is { Parameters.IsEmpty: false },
            ConstantArguments = ReadConstantArguments(constructor, members.Select(static item => item.Member)),
            RejectsUnknownMembers = attributes.Argument<int>("JsonUnmappedMemberHandling") == 1,
            IgnoresCase = settings.PropertyNameCaseInsensitive,
            ExtraMembers = extra.Member,
            UnreadNames = new EquatableArray<string>([.. unread]),
            IsAbstract = type.IsAbstract,
            DerivedTypes = derivedTypes,
            IsListed = entry is null && DerivedTypesReader.IsListed(type),
            HidesListedWriting = listedBases.Length > 0,
            HidesListedReading = listedBases.Any(static level => !level.IsAbstract),
            HidesBaseMethods = Bases(type).Any(ValueClassifier.HasJsonAttribute),
            UsesRelaxedEscaping = settings.UseRelaxedEscaping,
            IgnoresCycles = settings.ReferenceHandler == CycleReader.IgnoreCycles && members.Any(static item => item.Member is { Value.CanHoldObjects: true, Write: not WriteMode.Never }),
        };
    }

    private static EquatableArray<ConstantArgumentModel> ReadConstantArguments(IMethodSymbol? constructor, IEnumerable<MemberModel> members)
    {
        var read = new HashSet<int>(members.Select(static member => member.ParameterIndex));
        return new EquatableArray<ConstantArgumentModel>([.. (constructor?.Parameters ?? []).Where(parameter => !read.Contains(parameter.Ordinal))
            .Select(static parameter => new ConstantArgumentModel(parameter.Ordinal, DefaultValueFormatter.FormatArgument(parameter)))]);
    }

    private void ReportMix(INamedTypeSymbol type, int handler, IEnumerable<ITypeSymbol> contained)
    {
        var cycles = new CycleReader(compilation, handler, cancellation);
        foreach (string other in contained.Where(other => !cycles.Fits(other)).Select(static other => other.Name).Distinct().OrderBy(static name => name, StringComparer.Ordinal))
            Report(Diagnostics.MixedReferenceHandling, type, type.Name, other);
    }

    // Whether what is internal in the type can be used in this compilation.
    private bool ShowsInternals(INamedTypeSymbol type) =>
        SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) || type.ContainingAssembly.GivesAccessTo(compilation.Assembly);

    private static string NameOf(FoundMember found, JsonSettings settings) =>
        found.Attributes.Argument<string>("JsonPropertyName") ?? NamingPolicy.Apply(settings.PropertyNamingPolicy, found.Symbol.Name);

    private MemberModel? CreateMember(INamedTypeSymbol type, JsonAttributes typeAttributes, FoundMember found, IParameterSymbol? parameter, JsonSettings settings, int ofType)
    {
        string shown = $"{type.Name}.{found.Symbol.Name}";
        CheckAttributes(found.Symbol, found.Attributes);
        if (found.Attributes.Has("JsonInclude") && ((!found.CanRead && !found.CanWrite) || (entry is not null && found.IsPartlyHidden)))
            Report(Diagnostics.NotAccessible, found.Symbol, shown);
        int condition = JsonIgnoreConditions.Of(found.Attributes, ofType);
        if (found.IsRequired && condition is (JsonIgnoreConditions.Always or JsonIgnoreConditions.WhenReading))
            Report(Diagnostics.RequiredIsIgnored, found.Symbol, shown);
        if (condition == JsonIgnoreConditions.Always)
            return null;
        var converters = new ConverterReader(compilation, User(type));
        var classifier = new ValueClassifier(converters, _list, settings.UseStringEnumConverter);
        if (classifier.Classify(found.Type, found.Attributes) is not { } classified)
        {
            if (converters.Problem is { } problem)
                Report(Diagnostics.UnusableConverter, found.Symbol, shown, problem.Converter, problem.Reason);
            else
                Report(Diagnostics.UnsupportedMember, found.Symbol, shown, found.Type.ToDisplayString(), UnsupportedTypeAdvice.For(classifier.Unsupported ?? found.Type, compilation.Assembly));
            return null;
        }

        if (JsonIgnoreConditions.IsWritten(found.Attributes, ofType))
            _contained.UnionWith(classifier.JsonTypes);
        if (NumberHandling.Apply(classified, found.Attributes, typeAttributes) is not { } value)
        {
            Report(Diagnostics.NoNumbers, found.Symbol, shown);
            return null;
        }

        if (condition == JsonIgnoreConditions.WhenWritingNull && !value.CanBeNull && found.Attributes.Has("JsonIgnore"))
            Report(Diagnostics.UnsupportedAttribute, found.Symbol, shown, "JsonIgnore(Condition = WhenWritingNull) for a value that is never null");

        // The constructor needs its values in any case.
        ReadMode read = parameter is not null ? ReadMode.Constructor
            : condition == JsonIgnoreConditions.WhenReading ? ReadMode.None
            : !found.CanRead ? ReadMode.None
            : found.IsRequired ? ReadMode.Initializer
            : ReadMode.Assignment;
        if (read == ReadMode.None && condition != JsonIgnoreConditions.WhenReading && value.Kind is ValueKind.List or ValueKind.Set or ValueKind.Dictionary)
            Report(Diagnostics.NotFilled, found.Symbol, shown);

        return new MemberModel(SymbolNames.Escape(found.Symbol.Name), NameOf(found, settings), value)
        {
            Read = read,
            Write = !found.CanWrite ? WriteMode.Never : JsonIgnoreConditions.ToWriteMode(condition, value.CanBeNull),
            IsRequired = read != ReadMode.None && (found.IsRequired || found.Attributes.Has("JsonRequired")),
            IsPlain = found.IsPlain,
            DefaultValue = parameter is null ? "default!" : DefaultValueFormatter.Format(parameter),
            InitSetter = read == ReadMode.Assignment && found.IsInitOnly ? InitSetterReader.Read((IPropertySymbol)found.Symbol) : null,
            ParameterIndex = parameter?.Ordinal ?? -1,
        };
    }

    private void CheckCondition(INamedTypeSymbol type, JsonAttributes attributes, JsonSettings settings)
    {
        if (JsonIgnoreConditions.Of(attributes) == JsonIgnoreConditions.Always || settings.DefaultIgnoreCondition == JsonIgnoreConditions.Always)
            Report(Diagnostics.IgnoresAll, type, NameOf(type));
        if (settings.DefaultIgnoreCondition is JsonIgnoreConditions.WhenWriting or JsonIgnoreConditions.WhenReading)
            Report(Diagnostics.IdleCondition, type, NameOf(type));
    }

    private void CheckAttributes(ISymbol symbol, JsonAttributes attributes)
    {
        foreach (string name in attributes.Unsupported)
            Report(Diagnostics.UnsupportedAttribute, symbol, symbol.Name, name);
    }

    // What is wrong with a listed type is shown in the list: the type may be right for other arguments, or be somebody else's.
    private void Report(DiagnosticDescriptor descriptor, ISymbol symbol, params string[] arguments) =>
        _diagnostics.Add(DiagnosticModel.Create(descriptor, entry is null ? symbol.Locations.FirstOrDefault(static location => location.IsInSource) : LocationOf(entry), arguments));

    private Location? LocationOf(AttributeData attribute) => attribute.ApplicationSyntaxReference?.GetSyntax(cancellation).GetLocation();

    // From where the generated code looks at the type: from inside, or from a class beside it.
    private ISymbol User(INamedTypeSymbol type) => entry is null ? type : compilation.Assembly;

    private static string NameOf(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    private static bool IsFor(IParameterSymbol parameter, FoundMember member) =>
        string.Equals(parameter.Name, member.Symbol.Name, StringComparison.OrdinalIgnoreCase) && SymbolEqualityComparer.Default.Equals(parameter.Type, member.Type);

    private static IEnumerable<INamedTypeSymbol> Outward(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? level = type; level is not null; level = level.ContainingType)
            yield return level;
    }

    private static IEnumerable<INamedTypeSymbol> Bases(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? level = type.BaseType; level is not null; level = level.BaseType)
            yield return level;
    }

    private static IEnumerable<TypeDeclarationSyntax> Declarations(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).OfType<TypeDeclarationSyntax>();

    private static string Declare(INamedTypeSymbol type)
    {
        string keyword = type.TypeKind switch
        {
            TypeKind.Interface => "interface",
            TypeKind.Struct => type.IsRecord ? "record struct" : "struct",
            _ => type.IsRecord ? "record" : "class",
        };
        return $"partial {keyword} {SymbolNames.Escape(type.Name)}";
    }

    private static string FileName(INamedTypeSymbol type) =>
        string.Join(".", Namespaces(type).Reverse().Concat(Outward(type).Reverse().Select(static level => level.Name)));

    private static IEnumerable<string> Namespaces(INamedTypeSymbol type)
    {
        for (INamespaceSymbol level = type.ContainingNamespace; !level.IsGlobalNamespace; level = level.ContainingNamespace)
            yield return level.Name;
    }
}
