using System.Linq;
using Microsoft.CodeAnalysis;

namespace Odinson.Generator.Analysis;

// How much room a value takes on the stack.
internal static class StructSize
{
    private const int MostWords = 8;

    // Code that is still being written can have a struct that contains itself, which has no end.
    private const int DeepestStruct = 8;

    // Whether it is no more than eight fields, each of eight bytes at most.
    public static bool IsSmall(ITypeSymbol type) => CountWords(type, 0) <= MostWords;

    private static int CountWords(ITypeSymbol type, int depth)
    {
        if (type.TypeKind == TypeKind.TypeParameter)
            return MostWords + 1;
        if (!type.IsValueType || type.TypeKind != TypeKind.Struct || IsNumber(type.SpecialType))
            return 1;

        // These two can give a struct any size.
        if (depth == DeepestStruct || type.GetAttributes().Any(static attribute => attribute.AttributeClass?.Name is "InlineArrayAttribute" or "StructLayoutAttribute"))
            return MostWords + 1;

        int words = 0;
        foreach (IFieldSymbol field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic)
                continue;
            words += field.IsFixedSizeBuffer ? MostWords + 1 : CountWords(field.Type, depth + 1);
            if (words > MostWords)
                break;
        }

        return words;
    }

    // A number has a field of its own type.
    private static bool IsNumber(SpecialType type) => type is >= SpecialType.System_Boolean and <= SpecialType.System_Double or SpecialType.System_IntPtr or SpecialType.System_UIntPtr;
}
