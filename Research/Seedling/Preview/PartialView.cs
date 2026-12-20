// Generated preview. Pending means we still need evidence.
public static class PartialView
{
    public static string[] Inputs => ["Registration", "Public profile", "Room"];
    public static string[] Outputs => ["Lobby badge", "Staff roster", "Room sign"];
    public record Cell(string State, string? Text);
    private static readonly Cell Pending = new("pending", null);
    private static readonly Cell Withheld = new("withheld", null);
    private static Cell Show(string? text) => new("value", text);

    public static Cell[] Apply(string?[] fields)
    {
        if (fields.Length != 3) throw new ArgumentException();
        int mask = 0;
        for (int i = 0; i < fields.Length; i++)
            if (fields[i] is not null) mask |= 1 << i;
        return mask switch
        {
            0 => [Withheld, Withheld, Withheld],
            1 => [Withheld, Show(First(fields[0])?.ToUpperInvariant()), Withheld],
            2 => [Show(First(fields[1])?.ToUpperInvariant()), Withheld, Pending],
            3 => [Show(First(fields[1])?.ToUpperInvariant()), Show(First(fields[0])?.ToUpperInvariant()), Pending],
            4 => [Withheld, Withheld, Pending],
            5 => [Withheld, Show(First(fields[0])?.ToUpperInvariant()), Pending],
            6 => [Show(First(fields[1])?.ToUpperInvariant()), Withheld, Show(First(fields[1])?.ToUpperInvariant() + " \u00B7 " + fields[2]?.ToUpperInvariant())],
            7 => [Show(First(fields[1])?.ToUpperInvariant()), Show(First(fields[0])?.ToUpperInvariant()), Show(First(fields[1])?.ToUpperInvariant() + " \u00B7 " + fields[2]?.ToUpperInvariant())],
            _ => throw new InvalidOperationException()
        };
    }

    private static string? First(string? text) =>
        text is null ? null :
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
}
