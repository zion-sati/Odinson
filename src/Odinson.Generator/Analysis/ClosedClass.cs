using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace Odinson.Generator.Analysis;

// What the compiler says of closed classes. The generator also runs in compilers from before C# 15, where no class is closed and
// these methods don't exist, so it looks for them by name.
internal static class ClosedClass
{
    private static readonly Func<ITypeSymbol, bool>? Closed =
        (Func<ITypeSymbol, bool>?)typeof(ITypeSymbol).GetProperty("IsClosed")?.GetMethod.CreateDelegate(typeof(Func<ITypeSymbol, bool>));

    private static readonly MethodInfo? Derived = typeof(ITypeSymbol).GetMethod("GetClosedDerivedTypeInfo");

    public static bool Is(ITypeSymbol type) => Closed?.Invoke(type) == true;

    // The classes that derive from one of a library. For one of the project itself the compiler would look at every type.
    public static IEnumerable<INamedTypeSymbol> DerivedInLibrary(INamedTypeSymbol type)
    {
        object? found = Derived?.Invoke(type, [CancellationToken.None]);
        return found?.GetType().GetProperty("ClosedDerivedTypes")?.GetValue(found) as IEnumerable<INamedTypeSymbol> ?? [];
    }
}
