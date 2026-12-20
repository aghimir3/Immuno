using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Security.Cryptography;
using System.Text;
using static Microsoft.CodeAnalysis.CSharp.SyntaxKind;

namespace Immuno;

internal sealed record Candidate(string Project, string Type, string Method, int Inputs, string File, int Line, bool JsonArray)
{
    public string Action => $"{Project}::{Type}.{Method}";
}
internal sealed record Scan(Candidate[] Candidates, string[] Projects, SortedDictionary<string,int> Languages,
    string[] Notes, SortedDictionary<string,string> CSharpDigests, int SkippedLinks, int Unsupported)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public SortedDictionary<string,List<string>> Boundaries { get; init; } = new(StringComparer.Ordinal);
    [System.Text.Json.Serialization.JsonIgnore]
    public string[] Scripts { get; init; } = [];
}

// A local, syntax-only inventory. No builds, project evaluation, target assembly loads or API calls.
internal sealed class Discovery
{
    private static readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase)
        { "bin", "obj", "node_modules", "vendor", "dist", "build", "target", "packages",
          "coverage", "__pycache__", "venv", "out", "artifacts" };

    private readonly List<Candidate> candidates = [];
    private readonly List<string> scripts = [];
    private readonly SortedDictionary<string,List<string>> boundaries = new(StringComparer.Ordinal);
    private readonly List<string> projects = [], notes = [];
    private readonly SortedDictionary<string,int> languages = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string,string> digests = new(StringComparer.Ordinal);
    private int skipped, unsupported;

    public static Scan Read(string root)
    {
        var scan = new Discovery();
        scan.Visit(new DirectoryInfo(root), "", "(sources)");
        var unique = new List<Candidate>();
        foreach (var group in scan.candidates.GroupBy(x => x.Action, StringComparer.Ordinal))
        {
            if (group.Count() == 1) unique.Add(group.First());
            else scan.notes.Add($"Ambiguous method excluded: {group.Key}");
        }
        var collisions = unique.GroupBy(c => c.Type, StringComparer.Ordinal)
            .Where(g => g.Select(c => c.Project).Distinct().Count() > 1)
            .Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var collision in collisions) scan.notes.Add($"Type exists in multiple projects. Excluded {collision}");
        return new Scan(unique.Where(c => !collisions.Contains(c.Type)).OrderBy(c => c.Action, StringComparer.Ordinal).ToArray(),
            scan.projects.Order(StringComparer.Ordinal).ToArray(), scan.languages,
            scan.notes.Order(StringComparer.Ordinal).ToArray(), scan.digests, scan.skipped, scan.unsupported)
            { Boundaries = scan.boundaries, Scripts = scan.scripts.Order(StringComparer.Ordinal).ToArray() };
    }

    private void Visit(DirectoryInfo directory, string prefix, string? project)
    {
        var entries = directory.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal).ToArray();
        if (prefix.Length > 0 && entries.Any(e => e.Name == "immuno.generated.json")) return;
        var ordinary = entries.Where(e => !Paths.Linked(e)).ToArray();
        skipped += entries.Length - ordinary.Length;
        var local = ordinary.OfType<FileInfo>().Where(f => f.Extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase))
            .Select(f => prefix + f.Name).ToArray();
        projects.AddRange(local);
        if (local.Length == 1) project = local[0];
        if (local.Length > 1)
        {
            project = null;
            notes.Add($"More than one project in {prefix}./. No inferred bindings for ambiguous files.");
        }

        foreach (var item in ordinary)
        {
            if (item.Name.StartsWith('.')) continue;
            string file = prefix + item.Name;
            if (item is DirectoryInfo child)
            {
                if (!Skip.Contains(item.Name)) Visit(child, file + "/", project);
                continue;
            }
            string? language = item.Extension.ToLowerInvariant() switch
            {
                ".cs" => "C#", ".py" => "Python", ".java" => "Java", ".go" => "Go",
                ".js" or ".jsx" or ".cjs" or ".mjs" => "JavaScript", ".ts" or ".tsx" or ".mts" or ".cts" => "TypeScript",
                ".kt" => "Kotlin", ".rb" => "Ruby", ".rs" => "Rust", ".swift" => "Swift",
                ".php" => "PHP", ".fs" => "F#", ".cpp" or ".cc" or ".c" or ".h" => "C/C++",
                ".vb" => "Visual Basic", ".sql" => "SQL", ".scala" => "Scala", _ => null
            };
            if (language is null) continue;
            languages[language] = languages.GetValueOrDefault(language) + 1;
            if (language is "Python" or "TypeScript" or "Java" or "Rust" &&
                !file.EndsWith(".d.ts", StringComparison.OrdinalIgnoreCase) &&
                !file.EndsWith(".d.mts", StringComparison.OrdinalIgnoreCase) &&
                !file.EndsWith(".d.cts", StringComparison.OrdinalIgnoreCase)) scripts.Add(file);
            if (language != "C#" || project is null) continue;
            if (file.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".designer.cs", StringComparison.OrdinalIgnoreCase)) continue;
            if (((FileInfo)item).Length > 2 * 1024 * 1024)
            {
                notes.Add($"Skipped C# file larger than 2 MiB: {file}");
                continue;
            }
            string text;
            try { text = File.ReadAllText(item.FullName, new UTF8Encoding(false, true)).ReplaceLineEndings("\n"); }
            catch (DecoderFallbackException) { notes.Add($"Unsupported text encoding: {file}"); continue; }
            digests.Add(file, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
            Inspect(text, project, file);
        }
    }

    private void Inspect(string text, string project, string file)
    {
        var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.CSharp12));
        if (tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            notes.Add($"C# parse error. No bindings from {file}");
            return;
        }
        var root = tree.GetRoot();
        if (root.DescendantTrivia().Any(t => t.IsKind(IfDirectiveTrivia)))
        {
            notes.Add($"Conditional compilation requires review: {file}");
            return;
        }
        foreach (var type in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
            {
                var policy = Boundary(method) ?? PossibleHandoff(type, method);
                if (policy == null || type.TypeParameterList != null) continue;
                if (!boundaries.TryGetValue(project, out var list)) boundaries[project] = list = [];
                list.Add($"{file}:{method.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1}  {type.Identifier.ValueText}.{method.Identifier.ValueText}  [{policy}]");
            }
            if (!type.Modifiers.Any(PublicKeyword) || type.TypeParameterList != null ||
                type.Parent is not (CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)) continue;
            var parents = type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse()
                .Select(ns => string.Join(".", ns.Name.DescendantTokens().Where(t => t.IsKind(IdentifierToken)).Select(t => t.ValueText)));
            var name = string.Join(".", parents.Append(type.Identifier.ValueText));
            foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
            {
                if (!method.Modifiers.Any(PublicKeyword) || !method.Modifiers.Any(StaticKeyword)) continue;
                var args = method.ParameterList.Parameters;
                bool array = args.Count == 1 && IsVector(method.ReturnType) && IsVector(args[0].Type);
                bool plain = args.Count is 1 or 2 && IsText(method.ReturnType) && args.All(a => IsText(a.Type));
                if (method.TypeParameterList != null || !(plain || array) || method.Modifiers.Any(ExternKeyword) ||
                    method.Modifiers.Any(PartialKeyword) || method.ExplicitInterfaceSpecifier != null ||
                    args.Any(a => a.Modifiers.Count > 0 || a.Default != null))
                {
                    unsupported++;
                    continue;
                }
                candidates.Add(new Candidate(project, name, method.Identifier.ValueText, args.Count, file,
                    method.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1, array));
            }
        }
    }
    private static bool IsText(TypeSyntax? t) =>
        (t is NullableTypeSyntax n ? n.ElementType : t) is PredefinedTypeSyntax p && p.Keyword.IsKind(StringKeyword);
    private static bool IsVector(TypeSyntax? t) =>
        t is ArrayTypeSyntax a && a.RankSpecifiers.Count == 1 && a.RankSpecifiers[0].Rank == 1 && IsText(a.ElementType);

    // Only show a possible handoff beside a reader that already qualifies for preview.
    // The build hook resolves both symbols and records the final decision in coverage.txt.
    private static string? PossibleHandoff(ClassDeclarationSyntax owner, MethodDeclarationSyntax method)
    {
        if (!method.Modifiers.Any(PublicKeyword) || method.Modifiers.Any(StaticKeyword) ||
            !IsText(method.ReturnType) || method.ParameterList.Parameters.Count != 1) return null;
        var input = method.ParameterList.Parameters[0];
        var id = input.Identifier.ValueText;
        var statements = method.Body?.Statements ?? default;
        var result = method.ExpressionBody?.Expression;
        if (statements.Count is 1 or 2 && statements.Last() is ReturnStatementSyntax ret)
            result = ret.Expression;
        if (result is not InvocationExpressionSyntax call || call.ArgumentList.Arguments.Count != 1) return null;
        string? name = call.Expression switch
        {
            IdentifierNameSyntax target => target.Identifier.ValueText,
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } target => target.Name.Identifier.ValueText,
            _ => null
        };
        if (name == null) return null;
        var value = call.ArgumentList.Arguments[0].Expression;
        string fallback = id, detail = "";
        if (statements.Count == 2 && statements[0] is LocalDeclarationStatementSyntax local)
        {
            if (local.Declaration.Variables.Count != 1) return null;
            var variable = local.Declaration.Variables[0];
            if (variable.Initializer?.Value is not InvocationExpressionSyntax lookup ||
                lookup.Expression is not MemberAccessExpressionSyntax get ||
                get.Name.Identifier.ValueText != "GetValueOrDefault" ||
                get.Expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }))
                return null;
            var args = lookup.ArgumentList.Arguments;
            if (args.Count != 2 || args.Any(a => a.NameColon != null ||
                a.Expression.ToString() != id && !a.Expression.IsKind(NumericLiteralExpression))) return null;
            fallback = variable.Identifier.Text;
            detail = args.All(a => a.Expression.ToString() == id)
                ? ", resolved via " + get.Expression : ", strict original";
        }
        else if (statements.Count == 2)
        {
            if (statements[0] is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax set } ||
                !set.IsKind(SimpleAssignmentExpression) || set.Left.ToString() != id || value.ToString() != id) return null;
            value = set.Right;
        }
        if (value is not BinaryExpressionSyntax choice || !choice.IsKind(CoalesceExpression) ||
            choice.Right.ToString() != fallback || choice.Left is not (IdentifierNameSyntax or
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax })) return null;
        var targets = owner.Members.OfType<MethodDeclarationSyntax>().Where(m => m.Identifier.ValueText == name).ToArray();
        if (targets.Length != 1 || targets[0].ParameterList.Parameters.Count != 1 ||
            targets[0].Modifiers.Any(StaticKeyword) || Boundary(targets[0]) != "possible keyed lookup") return null;
        var other = targets[0].ParameterList.Parameters[0];
        return other.Identifier.ValueText == id && other.Type?.ToString() == input.Type?.ToString()
            ? $"possible handoff {id} -> {name}({id}), IMMUNO107{detail}, confirm in build coverage" : null;
    }

    // A conservative installation preview. The build uses symbols and the real source list.
    private static string? Boundary(MethodDeclarationSyntax m)
    {
        if (!m.Modifiers.Any(PublicKeyword) || m.Modifiers.Any(PartialKeyword) ||
            m.TypeParameterList != null || m.Body == null && m.ExpressionBody == null ||
            m.ParameterList.Parameters.Any(a => a.Modifiers.Count > 0))
            return null;
        var args = m.ParameterList.Parameters.ToArray();
        if (args.Length > 0 && args[^1].Type?.ToString().Split('.').Last() == "CancellationToken")
            args = args[..^1];
        if (args.Any(a => a.Default != null)) return null;
        if (m.Modifiers.Any(StaticKeyword))
        {
            if (args.Length is 1 or 2 && IsText(m.ReturnType) && args.All(p=>IsText(p.Type))) return "text";
            if (args.Length == 1 && IsVector(args[0].Type) && IsVector(m.ReturnType)) return "array";
        }
        if (args.Length == 1 && IsText(m.ReturnType) &&
            args[0].Type?.ToString() is "int" or "long" or "Guid" or "System.Guid" &&
            m.DescendantNodes().Any(n => n is ElementAccessExpressionSyntax ||
                n is IdentifierNameSyntax name && name.Identifier.ValueText is "TryGetValue" or "ContainsKey"))
            return "possible keyed lookup";
        return null;
    }
}
