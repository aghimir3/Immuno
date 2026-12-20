using System.Text;
using System.Text.Json;

namespace Seedling;

// Only fixed C# templates and numbered local variables become executable code.
// Seed labels and separators appear only as quoted string data.
public static partial class Emitter
{
    private static string Quote(string value) => JsonSerializer.Serialize(value);

    public static string Source(Seed seed, Rule[] rules)
    {
        var atoms = rules.SelectMany(r => r.Right is null
            ? new[] { r.Left } : new[] { r.Left, r.Right }).Distinct().ToArray();

        string Variable(Atom a) => $"part{Array.IndexOf(atoms, a)}";
        string Labels(string[] names) => string.Join(", ", names.Select(Quote));

        var code = new StringBuilder();
        code.AppendLine("// Generated from behavior. No search or model runs inside this app.");
        if (rules.Any(r => r.RequireAny != 0)) code.AppendLine("namespace Revised;");
        code.AppendLine("public static class Behavior");
        code.AppendLine("{");
        code.AppendLine($"    public static string[] Inputs => [{Labels(seed.Inputs)}];");
        code.AppendLine($"    public static string[] Outputs => [{Labels(seed.Outputs)}];");
        code.AppendLine();
        code.AppendLine("    public static string?[] Apply(string?[] values)");
        code.AppendLine("    {");
        code.AppendLine($"        if (values.Length != {seed.Inputs.Length}) throw new ArgumentException();");
        foreach (var atom in atoms)
        {
            string read = $"values[{atom.Field}]";
            if (atom.Piece != Piece.Whole) read = $"{atom.Piece}({read})";
            if (atom.Style != Style.Original) read += $"?.To{atom.Style}Invariant()";
            code.AppendLine($"        string? {Variable(atom)} = {read};");
        }

        code.AppendLine();
        code.AppendLine("        return");
        code.AppendLine("        [");
        foreach (var rule in rules)
        {
            if (rule.RequireAny != 0)
            {
                var missing = rule.RequiredFields().Select(i => $"values[{i}] is null");
                code.AppendLine($"            {string.Join(" && ", missing)} ? null :");
            }
            string left = Variable(rule.Left);
            if (rule.Right is null)
            {
                code.AppendLine($"            {left},");
                continue;
            }

            string right = Variable(rule.Right);
            string noLeft = rule.KeepRight ? right : "null";
            string noRight = rule.KeepLeft ? left : "null";
            code.AppendLine($"            {left} is null ? {noLeft} :");
            code.AppendLine($"                {right} is null ? {noRight} :");
            code.AppendLine($"                {left} + {Quote(rule.Separator)} + {right},");
        }
        code.AppendLine("        ];");
        code.AppendLine("    }");

        WordHelpers(code, atoms);
        code.AppendLine("}");
        return code.ToString();
    }

    private static void WordHelpers(StringBuilder code, IEnumerable<Atom> atoms)
    {
        foreach (var piece in atoms.Select(a => a.Piece).Distinct().Where(p => p != Piece.Whole))
        {
            code.AppendLine();
            code.AppendLine($"    private static string? {piece}(string? text) =>");
            code.AppendLine("        text is null ? null :");
            code.AppendLine($"        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).{piece}OrDefault() ?? \"\";");
        }
    }

    public static void WriteApp(string path, Seed seed, Result result, Revision? revision = null)
    {
        if (!result.Ready) throw new InvalidOperationException("Only a unique solution can be exported.");
        Directory.CreateDirectory(path);
        var host = revision is null ? ConsoleHost : "using Revised;" + Environment.NewLine + ConsoleHost;
        var projectName = revision is null ? "Grown.csproj" : "Revised.csproj";
        File.WriteAllText(Path.Combine(path, "Behavior.cs"), Source(seed, revision?.Rules ?? result.Rules));
        File.WriteAllText(Path.Combine(path, "Program.cs"), host + Environment.NewLine);
        File.WriteAllText(Path.Combine(path, projectName), Project + Environment.NewLine);
    }

    private const string ConsoleHost = """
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
        """;

    private const string Project = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net8.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>
        </Project>
        """;
}
