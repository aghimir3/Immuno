using Revised;
using System.Text.Json;

// Omit a field with a single dash. Use --json for literal dashes or empty strings.
string?[] fields;
if (args.Length == 2 && args[0] == "--json")
{
    fields = JsonSerializer.Deserialize<string?[]>(args[1]) ?? [];
    Console.WriteLine(JsonSerializer.Serialize(Behavior.Apply(fields)));
    return 0;
}
if (args.Length != Behavior.Inputs.Length)
{
    Console.WriteLine("Supply one value per field. A dash means unavailable.");
    Console.WriteLine(string.Join(" | ", Behavior.Inputs));
    return args.Length == 0 ? 0 : 2;
}
fields = Array.ConvertAll(args, x => x == "-" ? null : x);
var output = Behavior.Apply(fields);
for (int i = 0; i < output.Length; i++)
    Console.WriteLine($"{Behavior.Outputs[i],-20} {output[i] ?? "[withheld]"}");
return 0;
