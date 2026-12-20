namespace Seedling;

// These are the only building blocks. No application labels appear in the search.
public enum Piece { Whole, First, Last }
public enum Style { Original, Upper, Lower }

public sealed record Atom(int Field, Piece Piece, Style Style)
{
    public string? Read(string?[] input)
    {
        string? value = input[Field];
        if (value is null) return null;

        if (Piece != Piece.Whole)
        {
            var words = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            value = Piece == Piece.First ? words.FirstOrDefault() : words.LastOrDefault();
            value ??= "";
        }

        return Style switch
        {
            Style.Upper => value.ToUpperInvariant(),
            Style.Lower => value.ToLowerInvariant(),
            _ => value
        };
    }

    public string Describe(Seed seed) => $"{Style} {Piece} of {seed.Inputs[Field]}";
}

// A join may keep the surviving side, or withhold the whole output.
// The two choices are independent. A missing field never receives a made-up value.
public sealed record Rule(Atom Left, Atom? Right = null, string Separator = "",
                          bool KeepLeft = false, bool KeepRight = false, int RequireAny = 0)
{
    public IEnumerable<int> RequiredFields() =>
        Enumerable.Range(0, 6).Where(i => (RequireAny & (1 << i)) != 0);

    public string? Predict(string?[] input)
    {
        if (RequireAny != 0 && (RequireAny & Revision.Mask(input)) == 0) return null;
        var left = Left.Read(input);
        if (Right is null) return left;
        var right = Right.Read(input);
        if (left is null) return KeepRight ? right : null;
        if (right is null) return KeepLeft ? left : null;
        return left + Separator + right;
    }

    public string Describe(Seed seed)
    {
        if (Right is null) return Left.Describe(seed);
        string keep = (KeepLeft, KeepRight) switch
        {
            (true, true) => "either side",
            (true, false) => "left only",
            (false, true) => "right only",
            _ => "neither"
        };
        return $"{Left.Describe(seed)} + '{Separator}' + {Right.Describe(seed)}. Keep {keep} when alone.";
    }
}

public static class Grammar
{
    public static IEnumerable<Rule> Enumerate(int inputCount)
    {
        var atoms = (from field in Enumerable.Range(0, inputCount)
                     from piece in Enum.GetValues<Piece>()
                     from style in Enum.GetValues<Style>()
                     select new Atom(field, piece, style)).ToArray();

        foreach (var atom in atoms) yield return new Rule(atom);

        foreach (var left in atoms)
        foreach (var right in atoms)
        {
            if (left.Field == right.Field) continue;
            foreach (var join in new[] { " · ", " / ", " " })
            for (int mask = 0; mask < 4; mask++)
                yield return new Rule(left, right, join, (mask & 1) != 0, (mask & 2) != 0);
        }
    }
}
