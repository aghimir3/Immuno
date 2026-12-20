using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Immuno;

internal static class Installer
{
    private const string Tag = "  <Import Project=\".immuno/Immuno.targets\" Label=\"Immuno.Managed.v1\" />";
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly string[] Assets = ["Weave.source", "Guard.source", "Immuno.targets"];

    // Only exact, unedited hook assets from earlier releases can be upgraded in place.
    private static bool PreviousAsset(string name, string content) => name switch
    {
        "Guard.source" => Output.Fingerprint(content) == "CA8F69ABB2E0558D53F132466E4FE575B4FCBC27E462C829668B4E59A9C79ADB",
        "Weave.source" => Output.Fingerprint(content) is "4C1A4CDC34B04CAE1565B4A21CB6BB6D00B32665C953A1453D82CC0950B11587"
            or "E2F4B9AC7C77DFA4B03AD9126468A9E062FB4C0135E76A524BF378286FF00854",
        _ => false
    };

    internal sealed record Change(string Path, byte[]? Before, byte[]? After);

    private static string Asset(string name)
    {
        using var file = typeof(Installer).Assembly.GetManifestResourceStream("Weaving/" + name)
            ?? throw new IOException("Missing build resource " + name);
        using var reader = new StreamReader(file);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    public static int Execute(string mode, string root, Scan scan)
    {
        bool remove = mode == "unprotect";
        int chosen = 0;
        var writes = new List<Change>();
        var cleanup = new List<string>();
        foreach (string note in scan.Notes) Console.WriteLine("Review   " + note);
        foreach (var grouping in scan.Projects.GroupBy(p => Path.GetDirectoryName(p) ?? "", StringComparer.Ordinal))
        {
            string home = Path.Combine(root, grouping.Key, ".immuno");
            Paths.PlainPath(home);
            bool existing = Directory.Exists(home);
            if (grouping.Count() > 1)
            {
                if (existing) throw new IOException($"Multiple projects share {home}. Cannot safely update.");
                Console.WriteLine($"Skipped  {grouping.Key}/ contains multiple projects.");
                continue;
            }
            string name = grouping.Single();
            string file = Path.Combine(root, name);
            if (Paths.Linked(new FileInfo(file))) throw new IOException("Linked project refused.");
            var before = File.ReadAllBytes(file);
            string xml = Utf8.GetString(before);
            string eol = xml.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            string patch = Tag + eol;
            bool installed = xml.Contains(patch, StringComparison.Ordinal);
            if (installed != xml.Contains("Immuno.Managed.", StringComparison.Ordinal) ||
                installed && xml.IndexOf(patch,StringComparison.Ordinal) != xml.LastIndexOf(patch,StringComparison.Ordinal))
                throw new IOException($"Modified or duplicate Immuno import in {name}. Keep this project intact.");
            bool eligible = scan.Boundaries.TryGetValue(name, out var methods);
            if (!installed && (remove || !eligible) && !existing)
            {
                if (!remove) Console.WriteLine($"Skipped  {name} (no supported boundary found)");
                continue;
            }
            if (!installed && existing)
                throw new IOException($"Unowned or disconnected .immuno directory in {name}. No changes made.");

            using var xmlReader = XmlReader.Create(new StringReader(xml.TrimStart('\uFEFF')),
                new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var project = XDocument.Load(xmlReader).Root ?? throw new IOException("Missing project root.");
            foreach (var import in project.Elements("Import"))
            {
                const string suffix = ".Managed.v1";
                string label = (string?)import.Attribute("Label") ?? "";
                if (label == "Immuno.Managed.v1" || !label.EndsWith(suffix,StringComparison.Ordinal)) continue;
                string tool = label[..^suffix.Length];
                string? path = ((string?)import.Attribute("Project"))?.Replace('\\','/');
                if (string.Equals(path, $".{tool}/{tool}.targets",StringComparison.OrdinalIgnoreCase))
                    throw new IOException($"A previous installation exists in {name}. Run its original unprotect command first.");
            }
            string? sdk = project.Attribute("Sdk")?.Value;
            if (!installed && (project.Name != "Project" || sdk is not ("Microsoft.NET.Sdk" or "Microsoft.NET.Sdk.Web" or "Microsoft.NET.Sdk.Worker" or "Microsoft.NET.Sdk.Razor")))
            {
                Console.WriteLine($"Skipped  {name} (not a supported SDK project)");
                continue;
            }
            if (!installed && !Compatible(project!))
            {
                Console.WriteLine($"Skipped  {name} (requires .NET 8+ targets)");
                continue;
            }
            if (installed && project!.Elements("Import").Count(e => (string?)e.Attribute("Label") == "Immuno.Managed.v1" &&
                    (string?)e.Attribute("Project") == ".immuno/Immuno.targets") != 1)
                throw new IOException($"The managed import in {name} has been changed.");
            if (!eligible && !remove)
                throw new IOException($"No remaining candidate for {name}. Review the source or unprotect the project.");
            chosen++;
            Console.WriteLine($"{(installed ? "Hooked  " : "Eligible")} {name}");
            if (methods != null) foreach (var method in methods) Console.WriteLine("         " + method);
            foreach (var asset in Assets)
            {
                string path = Path.Combine(home,asset);
                var info = new FileInfo(path);
                if (info.LinkTarget != null || (info.Exists && Paths.Linked(info)) || Directory.Exists(path))
                    throw new IOException($"Invalid managed path {path}");
                string expected = Asset(asset);
                if (info.Exists)
                {
                    var current = File.ReadAllBytes(path);
                    var content = Utf8.GetString(current).ReplaceLineEndings("\n");
                    if (content != expected)
                    {
                        if (!installed || !PreviousAsset(asset,content))
                            throw new IOException($"Local edits or version mismatch. Keeping {path}.");
                        if (!remove)
                        {
                            Console.WriteLine($"Upgrade  {name} (.immuno/{asset})");
                            writes.Add(new Change(path,current,Utf8.GetBytes(expected)));
                        }
                    }
                    if (remove) writes.Add(new Change(path,current,null));
                }
                else if (!remove) writes.Add(new Change(path,null,Utf8.GetBytes(expected)));
            }

            if (!installed && !remove)
            {
                if (xml.Contains(".immuno/", StringComparison.OrdinalIgnoreCase))
                    throw new IOException($"Review the existing custom hook in {name}.");
                string next;
                if (xml.TrimEnd().EndsWith("</Project>",StringComparison.Ordinal))
                    next = xml.Insert(xml.LastIndexOf("</Project>",StringComparison.Ordinal),patch);
                else if (project.IsEmpty && xml.TrimEnd().EndsWith("/>", StringComparison.Ordinal))
                    next = xml.Remove(xml.LastIndexOf("/>",StringComparison.Ordinal),2)
                        .Insert(xml.LastIndexOf("/>",StringComparison.Ordinal),">" + eol +
                                "  <!-- Immuno originally empty -->" + eol + patch + "</Project>");
                else throw new IOException($"Unsupported project layout in {name}.");
                writes.Add(new Change(file,before,Utf8.GetBytes(next)));
            }
            if (installed && remove)
            {
                string empty = ">" + eol + "  <!-- Immuno originally empty -->" + eol + patch + "</Project>";
                string restored = xml.Contains(empty, StringComparison.Ordinal)
                    ? xml.Replace(empty, "/>", StringComparison.Ordinal)
                    : xml.Replace(patch, "", StringComparison.Ordinal).Replace("  <!-- Immuno originally empty -->" + eol, "", StringComparison.Ordinal);
                writes.Insert(0, new Change(file,before,Utf8.GetBytes(restored)));
                cleanup.Add(home);
            }
        }

        if (scan.Boundaries.ContainsKey("(sources)")) Console.WriteLine("Skipped  loose sources with no .csproj.");
        int scripted = Scripts.Prepare(mode, root, scan.Scripts, writes, out bool handoffs);
        if (scripted > 0) chosen++;
        if (!remove && (handoffs || scan.Boundaries.Values.SelectMany(x => x).Any(x => x.Contains("[possible handoff "))))
        {
            Console.WriteLine("Review   Handoffs expect the original ID unless a listed lookup resolves it. Check that map's authority.");
            Console.WriteLine("         A legitimate merge or redirect can also stop. Check the listed methods and test both paths.");
        }
        if (chosen == 0)
        {
            Console.WriteLine(remove ? "No managed hooks found." : "No supported projects. No protection installed.");
            return remove ? 0 : 4;
        }
        if (mode == "plan" || mode == "verify")
        {
            if (mode == "verify" && writes.Count == 0)
                Console.WriteLine("Installation matches. Rebuild and run your tests to check behavior.");
            Console.WriteLine($"{chosen} selected {(chosen == 1 ? "project" : "projects")}, {writes.Count} pending file changes. No writes.");
            return mode == "verify" && writes.Count != 0 ? 3 : 0;
        }
        Commit(writes);
        foreach (var home in cleanup)
            if (Directory.Exists(home) && !Directory.EnumerateFileSystemEntries(home).Any()) Directory.Delete(home);
        Console.WriteLine($"{chosen} {(chosen == 1 ? "project" : "projects")}, {writes.Count} changes. " + (remove
            ? "Rebuild compiled applications to remove guards."
            : "Rebuild compiled applications. Review coverage and run your tests."));
        return 0;
    }

    private static bool Compatible(XElement project)
    {
        var frameworks = project.Descendants().Where(e => e.Name.LocalName is "TargetFramework" or "TargetFrameworks")
            .SelectMany(x => x.Value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        foreach (var tfm in frameworks)
        {
            if (tfm.Contains("$(", StringComparison.Ordinal)) continue;
            if (!tfm.StartsWith("net",StringComparison.Ordinal) ||
                !Version.TryParse(tfm[3..].Split('-')[0], out var version) || version.Major < 8) return false;
        }
        return true; // Frameworks inherited from props are checked by the hook at build time.
    }

    private static void Commit(List<Change> changes)
    {
        var applied = new Stack<Change>();
        try
        {
            foreach (var change in changes)
            {
                Apply(change.Path,change.Before,change.After);
                applied.Push(change);
            }
        }
        catch
        {
            foreach (var change in applied) Apply(change.Path,change.After,change.Before);
            throw;
        }
    }

    private static void Apply(string path, byte[]? before, byte[]? after)
    {
        var folder = Path.GetDirectoryName(path)!;
        Paths.PlainPath(folder);
        if (before is null ? File.Exists(path) : !File.ReadAllBytes(path).AsSpan().SequenceEqual(before))
            throw new IOException("Concurrent edit detected. Stopping installation.");
        if (after is null) { File.Delete(path); return; }
        Directory.CreateDirectory(folder);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp,FileMode.CreateNew,FileAccess.Write)) stream.Write(after);
            if (!OperatingSystem.IsWindows() && before != null) File.SetUnixFileMode(temp,File.GetUnixFileMode(path));
            File.Move(temp,path,overwrite:before != null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
