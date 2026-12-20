using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Immuno;

internal static class Paths
{
    public static bool Linked(FileSystemInfo item) =>
        item.LinkTarget != null || (item.Attributes & FileAttributes.ReparsePoint) != 0;

    public static void PlainPath(string path)
    {
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
        {
            if (dir.LinkTarget != null || (dir.Exists && Linked(dir)))
                throw new IOException("Use a physical path without symbolic links or junctions.");
        }
    }

    public static bool Inside(string parent, string child)
    {
        string relative = Path.GetRelativePath(parent, child);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }
}

internal static class Output
{
    public const string Marker = "immuno.generated.json";
    public static string Fingerprint(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // Only compare relative paths supplied by the generator. An old manifest is
    // never allowed to select a file to read, update or delete.
    public static bool Install(string folder, SortedDictionary<string,string> plan, string mode)
    {
        var changes = new List<string>();
        foreach (var (name, content) in plan)
        {
            string file = Path.Combine(folder, name);
            Paths.PlainPath(Path.GetDirectoryName(file)!);
            var info = new FileInfo(file);
            if (info.LinkTarget != null || (info.Exists && Paths.Linked(info)) || Directory.Exists(file))
                throw new IOException($"Invalid generated file location: {name}");
            if (!info.Exists || !File.ReadAllBytes(file).AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(content)))
                changes.Add(name);
        }

        if (changes.Count == 0) { Console.WriteLine("Up to date. No writes."); return true; }
        if (mode == "check")
        {
            foreach (var file in changes) Console.WriteLine($"Drift  {file}");
            return false;
        }
        bool populated = Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();
        if (populated)
        {
            if (mode != "update") throw new IOException("Destination differs. Use check, then update, or choose a fresh --out folder.");
            var marker = Path.Combine(folder, Marker);
            if (!File.Exists(marker)) throw new IOException("Destination has no Immuno manifest. Use an empty folder.");
            var old = JsonSerializer.Deserialize<SortedDictionary<string,string>>(File.ReadAllText(marker))
                ?? throw new IOException("Cannot read output manifest.");
            foreach (var name in changes.Where(x => x != Marker))
            {
                string file = Path.Combine(folder, name);
                if (File.Exists(file) && (!old.TryGetValue(name, out var digest) ||
                    digest != Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))))
                    throw new IOException($"Keeping edited file {name}. Regenerate to a new folder for comparison.");
            }
        }

        foreach (var name in changes.OrderBy(x => x == Marker))
        {
            string file = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                stream.Write(Encoding.UTF8.GetBytes(plan[name]));
            File.Move(temporary, file, overwrite: populated && mode == "update");
        }
        Console.WriteLine($"Wrote {changes.Count} files to {folder}");
        return true;
    }
}
