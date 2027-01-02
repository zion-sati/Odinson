using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Odinson.Reading;

// The one place that turns a reader's error into an exception. The numbers are never negative, and without a sign they need no culture.
internal static class JsonErrors
{
    private const byte LineFeed = (byte)'\n';

    [DoesNotReturn]
    public static void Throw(ReadOnlySpan<byte> json, JsonError error, int position, JsonFault? fault)
    {
        ReadOnlySpan<byte> before = json[..position];
        throw Create(error, fault, JsonPath.Find(before), before.Count(LineFeed), ColumnAfter(before));
    }

    // For a value that begins somewhere in a longer document. Apart, as most programs never read one.
    [DoesNotReturn]
    public static void ThrowInside(JsonOrigin origin, ReadOnlySpan<byte> json, JsonError error, int position, JsonFault? fault)
    {
        ReadOnlySpan<byte> before = json[..position];
        string path = JsonPath.Find(before, origin.Before)[1..];
        path = origin.Index is { } index ? string.Concat(["$[", ((ulong)index).ToString(), "]", path]) : string.Concat([origin.Path, path]);
        ReadOnlySpan<byte> inside = before[origin.Start..];
        int lines = inside.Count(LineFeed);
        throw Create(error, fault, path, origin.Line + lines, ColumnAfter(inside) + (lines == 0 ? origin.Column : 0));
    }

    private static int ColumnAfter(ReadOnlySpan<byte> before) => before.Length - before.LastIndexOf(LineFeed) - 1;

    private static JsonException Create(JsonError error, JsonFault? fault, string path, long line, long column) =>
        new(string.Concat([Describe(error, fault), " Path: ", path, " | LineNumber: ", ((ulong)line).ToString(), " | BytePositionInLine: ", ((ulong)column).ToString(), "."]), path, line, column, fault?.Cause);

    private static string Describe(JsonError error, JsonFault? fault) => error switch
    {
        JsonError.UnexpectedEnd => "The JSON ends too early.",
        JsonError.UnexpectedByte => "The JSON has something else here than the type expects.",
        JsonError.DataAfterValue => "There is more data after the JSON value.",
        JsonError.TooDeep => "The JSON is nested more than 64 levels deep.",
        JsonError.ControlCharacterInString => "A string contains a control character that is not escaped.",
        JsonError.InvalidEscape => "A string contains an invalid escape.",
        JsonError.InvalidText => "A string contains invalid UTF-8 or half of a surrogate pair.",
        JsonError.InvalidNumber => "This is not a number of the expected kind.",
        JsonError.NumberOutOfRange => "The number does not fit the type.",
        JsonError.InvalidValue => "The string does not have the form that the type needs.",
        JsonError.UnknownMember => "The type has no member of this name.",
        JsonError.MissingMember or JsonError.InvalidDerivedType or JsonError.ConverterFailed => fault!.Message,
        _ => throw new ArgumentOutOfRangeException(nameof(error), error, null),
    };
}
