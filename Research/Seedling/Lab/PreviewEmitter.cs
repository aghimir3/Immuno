using System.Text;

namespace Seedling;

public static partial class Emitter
{
    public static string PreviewSource(Seed seed, Stage stage)
    {
        if (stage.PossiblePrograms == 0)
            throw new InvalidOperationException("Contradictory evidence cannot produce a preview.");
        var atoms = new HashSet<Atom>();
        string Read(Atom atom)
        {
            atoms.Add(atom);
            // This expression is reached only when the source bit is set.
            var value = $"fields[{atom.Field}]";
            if (atom.Piece != Piece.Whole) value = $"{atom.Piece}({value})";
            if (atom.Style != Style.Original) value += $"?.To{atom.Style}Invariant()";
            return value;
        }

        string Render(Decision decision)
        {
            if (!decision.Settled) return "Pending";
            if (decision.Expression is not Rule rule) return "Withheld";
            var value = Read(rule.Left);
            if (rule.Right is not null) value += $" + {Quote(rule.Separator)} + {Read(rule.Right)}";
            return $"Show({value})";
        }

        var code = new StringBuilder();
        code.AppendLine("// Generated preview. Pending means we still need evidence.");
        code.AppendLine("public static class PartialView");
        code.AppendLine("{");
        code.AppendLine($"    public static string[] Inputs => [{string.Join(", ", seed.Inputs.Select(Quote))}];");
        code.AppendLine($"    public static string[] Outputs => [{string.Join(", ", seed.Outputs.Select(Quote))}];");
        code.AppendLine("    public record Cell(string State, string? Text);");
        code.AppendLine("    private static readonly Cell Pending = new(\"pending\", null);");
        code.AppendLine("    private static readonly Cell Withheld = new(\"withheld\", null);");
        code.AppendLine("    private static Cell Show(string? text) => new(\"value\", text);");
        code.AppendLine();
        code.AppendLine("    public static Cell[] Apply(string?[] fields)");
        code.AppendLine("    {");
        code.AppendLine($"        if (fields.Length != {seed.Inputs.Length}) throw new ArgumentException();");
        code.AppendLine("        int mask = 0;");
        code.AppendLine("        for (int i = 0; i < fields.Length; i++)");
        code.AppendLine("            if (fields[i] is not null) mask |= 1 << i;");
        code.AppendLine("        return mask switch");
        code.AppendLine("        {");
        for (int mask = 0; mask < stage.Table.Length; mask++)
            code.AppendLine($"            {mask} => [{string.Join(", ", stage.Table[mask].Select(Render))}],");
        code.AppendLine("            _ => throw new InvalidOperationException()");
        code.AppendLine("        };");
        code.AppendLine("    }");
        WordHelpers(code, atoms);
        code.AppendLine("}");
        return code.ToString();
    }

    public static void WritePreview(string path, Seed seed, Stage stage)
    {
        var code = PreviewSource(seed, stage);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "PartialView.cs"), code);
        File.WriteAllText(Path.Combine(path, "Program.cs"), PreviewHost + Environment.NewLine);
        File.WriteAllText(Path.Combine(path, "Preview.csproj"), Project + Environment.NewLine);
    }

    private const string PreviewHost = """
        if (args.Length != PartialView.Inputs.Length)
        {
            Console.WriteLine("Supply one value per field. A dash means unavailable.");
            Console.WriteLine(string.Join(" | ", PartialView.Inputs));
            return args.Length == 0 ? 0 : 2;
        }
        var result = PartialView.Apply(Array.ConvertAll(args, x => x == "-" ? null : x));
        for (int i = 0; i < result.Length; i++)
            Console.WriteLine($"{PartialView.Outputs[i],-20} {result[i].Text ?? "[" + result[i].State + "]"}");
        return 0;
        """;
}
