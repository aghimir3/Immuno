// Generated from behavior. No search or model runs inside this app.
namespace Revised;
public static class Behavior
{
    public static string[] Inputs => ["Registration", "Public profile", "Room"];
    public static string[] Outputs => ["Lobby badge", "Staff roster", "Room sign"];

    public static string?[] Apply(string?[] values)
    {
        if (values.Length != 3) throw new ArgumentException();
        string? part0 = First(values[1])?.ToUpperInvariant();
        string? part1 = First(values[0])?.ToUpperInvariant();
        string? part2 = values[2]?.ToUpperInvariant();

        return
        [
            part0,
            part1,
            values[0] is null && values[1] is null ? null :
            part0 is null ? part2 :
                part2 is null ? null :
                part0 + " \u00B7 " + part2,
        ];
    }

    private static string? First(string? text) =>
        text is null ? null :
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
}
