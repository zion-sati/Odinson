using System.Linq;
using System.Text;
using Odinson.Formats;
using Odinson.Generator.Model;

namespace Odinson.Generator.Emission;

// Writes what the methods for enums by name do. Suffix is what the library's methods for one place of a value end in.
internal sealed class EnumBodies(CodeWriter code, Spelling spelling, string suffix) : IValueBodies
{
    // With fewer names, one after the other is as fast.
    private const int LeastPlaced = 8;

    private const string Library = "global::Odinson.Formats.JsonEnum";

    public void EmitRead(ValueModel value) =>
        code.Line($"return unchecked(({value.TypeName}){Library}.Read{suffix}(ref reader, {Names(value.Names!, static name => name)}{Places(value.Names!, static name => NameHash.Mix(Encoding.UTF8.GetBytes(name.Text)))}));");

    public void EmitWrite(ValueModel value) =>
        code.Line($"{Library}.Put{suffix}(ref writer, unchecked((ulong)values), {Names(value.Names!, spelling.Escape)}{(GoUpByOne(value.Names!) ? "" : Places(value.Names!, static name => name.Value))});");

    private static string Names(EnumModel model, System.Func<string, string> spell)
    {
        string[] names = [.. model.Names.Select(name => spell(name.Text))];
        int end = 0;
        var ends = names.Zip(model.Names, (name, about) =>
        {
            end += Encoding.UTF8.GetByteCount(name);
            return about.IsExact ? ~end : end;
        });
        return $"new({Literals.Utf8(string.Concat(names))}, [{string.Join(", ", ends)}], [{string.Join(", ", model.Names.Select(static name => name.Value))}], " +
            $"{model.Maximum}, {(model.IsSigned ? "true" : "false")}, {(model.CanCombine ? "true" : "false")})";
    }

    // Then the value itself says where its name is.
    private static bool GoUpByOne(EnumModel model) =>
        !model.CanCombine && model.Names.Select(static (name, index) => unchecked(name.Value - (ulong)index)).Distinct().Count() < 2;

    // Where a name is looked for: at the place that its bytes or its value give, or the next free one. Of some multipliers, the one
    // that leaves the most names at their own place is taken. They are always the same, and so is the program.
    private static string Places(EnumModel model, System.Func<EnumNameModel, ulong> mix)
    {
        if (model.Names.Count < LeastPlaced || model.Names.Count > ushort.MaxValue)
            return "";

        ulong[] mixed = [.. model.Names.Select(mix)];
        int shift = 63;
        while (1 << (64 - shift) < mixed.Length * 2)
            shift--;

        ushort[] best = [];
        ulong bestMultiplier = 0;
        int fewestMoves = int.MaxValue;
        ulong state = 0;
        for (int attempt = 0; attempt < 256 && fewestMoves > 0; attempt++)
        {
            state = unchecked(state * 6364136223846793005 + 1442695040888963407);
            ulong multiplier = state | 1;
            var places = new ushort[1 << (64 - shift)];
            int moves = 0;
            for (int i = 0; i < mixed.Length; i++)
            {
                int place = NameHash.PlaceOf(mixed[i], multiplier, shift);
                for (; places[place] != 0; place = (place + 1) & (places.Length - 1))
                    moves++;
                places[place] = (ushort)(i + 1);
            }

            if (moves < fewestMoves)
                (best, bestMultiplier, fewestMoves) = (places, multiplier, moves);
        }

        return $", [{string.Join(", ", best)}], {bestMultiplier}";
    }
}
