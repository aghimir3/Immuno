using System.Diagnostics;
using System.Text;
using System.Text.Json;
using static Immuno.Installer;

namespace Immuno;

// Parsers return insertions in UTF-16 coordinates. Only this installer writes source files.
// The journal stores offsets and hashes, not a copy of anyone's source code.
internal static class Scripts
{
    private const string Ledger = ".immuno-sources.json";
    private const string Marker = "Immuno:managed:v1";
    private static readonly UTF8Encoding Utf8 = new(false,true);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record Cut(int At, int Length);
    private sealed record Entry(string Path, string Language, string Original, string Woven, Cut[] Cuts, string[] Features);
    private sealed record Manifest(int Version, Entry[] Files);
    private sealed record Input(string Path, string Code, string Key);
    private sealed record Insert(int At, string Text);
    private sealed record Answer(string Path, string[] Notes, string[] Features, Insert[] Inserts);
    private sealed record FileState(byte[] Bytes, string Code, bool Bom, string Eol)
    {
        public byte[] Render(string value) =>
            Utf8.GetBytes((Bom ? "\uFEFF" : "") + value.Replace("\n", Eol, StringComparison.Ordinal));
    }

    private static string Restore(string body, Entry item)
    {
        if (item.Cuts is not { Length: > 0 } || !body.Contains(Marker, StringComparison.Ordinal) ||
            Output.Fingerprint(body) != item.Woven)
            throw new IOException($"Keeping edits to {item.Path}. Save your changes separately, restore the protected version, then unprotect before editing.");
        var original = new StringBuilder();
        int cursor = 0;
        foreach (var edit in item.Cuts)
        {
            if (edit.At < cursor || edit.Length < 1 || edit.At > body.Length - edit.Length)
                throw new IOException("Invalid source ledger.");
            original.Append(body,cursor,edit.At-cursor);
            cursor = edit.At + edit.Length;
        }
        original.Append(body,cursor,body.Length-cursor);
        if (Output.Fingerprint(original.ToString()) != item.Original)
            throw new IOException($"Rollback verification failed for {item.Path}. Nothing written.");
        return original.ToString();
    }

    public static int Prepare(string mode, string root, string[] paths, List<Change> changes, out bool handoffs)
    {
        handoffs = false;
        string journal = Path.Combine(root,Ledger);
        var info = new FileInfo(journal);
        if (info.LinkTarget != null || (info.Exists && Paths.Linked(info)) || Directory.Exists(journal))
            throw new IOException($"Unsafe {Ledger} location.");
        var previous = info.Exists ? File.ReadAllBytes(journal) : null;
        var manifest = previous == null ? new Manifest(1,[]) :
            JsonSerializer.Deserialize<Manifest>(previous,Json) ?? throw new IOException("Invalid source ledger.");
        if (manifest.Version != 1 || manifest.Files == null || previous != null && manifest.Files.Length == 0)
            throw new IOException("Unknown or empty source ledger.");
        var old = manifest.Files.ToDictionary(e=>e.Path,StringComparer.Ordinal);
        if (old.Keys.Except(paths,StringComparer.Ordinal).Any())
            throw new IOException($"Tracked file missing or excluded. Review {Ledger} before continuing.");
        bool undo = mode == "unprotect";
        var inputs = new Dictionary<string,FileState>(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            string name = Path.Combine(root,path);
            if (undo && !old.ContainsKey(path)) continue;
            if (new FileInfo(name).Length > 4_194_304 && !old.ContainsKey(path))
            {
                Console.WriteLine($"Skipped  {path} (larger than 4 MiB)");
                continue;
            }
            var bytes = File.ReadAllBytes(name);
            var body = Utf8.GetString(bytes);
            bool bom = body.StartsWith('\uFEFF');
            if (bom) body = body[1..];
            string eol = body.Contains("\r\n",StringComparison.Ordinal) ? "\r\n" : "\n";
            var code = body.Replace("\r\n","\n",StringComparison.Ordinal);
            if (code.Contains('\r') || eol == "\r\n" && body.Contains('\n') && body != code.Replace("\n",eol))
                throw new IOException($"Mixed or unsupported line endings in {path}.");
            if (old.TryGetValue(path,out var record)) code = Restore(code,record);
            if (code.Contains(Marker,StringComparison.Ordinal))
                throw new IOException($"Unowned guard in {path}. Run against its original repository root.");
            var state = new FileState(bytes,code,bom,eol);
            if (undo) changes.Add(new Change(name,bytes,state.Render(code)));
            else inputs.Add(path,state);
        }
        if (undo)
        {
            if (previous != null) changes.Add(new Change(journal,previous,null));
            return old.Count;
        }

        var entries = new List<Entry>();
        foreach (var group in inputs.GroupBy(x => Path.GetExtension(x.Key).ToLowerInvariant() switch
        {
            ".py" => "Python", ".ts" or ".tsx" or ".mts" or ".cts" => "TypeScript",
            ".java" => "Java", ".rs" => "Rust",
            _ => throw new IOException($"Unsupported source path {x.Key}")
        }))
        {
            string language = group.Key;
            var files = group.Select(x=>new Input(x.Key,x.Value.Code,Output.Fingerprint(x.Key)[..12]));
            foreach (var batch in files.Chunk(64))
            {
                var answers = Parse(batch,language);
                if (!batch.Select(x=>x.Path).SequenceEqual(answers.Select(x=>x.Path)))
                    throw new IOException("Unexpected parser response.");
                foreach (var item in answers)
                {
                    foreach (var note in item.Notes) Console.WriteLine($"Skipped  {item.Path}  {note}");
                    if (item.Inserts.Length == 0)
                    {
                        if (old.ContainsKey(item.Path)) throw new IOException("Coverage changed. Unprotect first.");
                        continue;
                    }
                    var state = inputs[item.Path];
                    var woven = new StringBuilder();
                    var cuts = new List<Cut>();
                    int cursor = 0;
                    foreach (var edit in item.Inserts)
                    {
                        if (edit.At < cursor || edit.At > state.Code.Length || string.IsNullOrEmpty(edit.Text))
                            throw new IOException("Invalid source insertion.");
                        woven.Append(state.Code,cursor,edit.At-cursor);
                        cuts.Add(new Cut(woven.Length,edit.Text.Length));
                        woven.Append(edit.Text);
                        cursor = edit.At;
                    }
                    woven.Append(state.Code,cursor,state.Code.Length-cursor);
                    string final = woven.ToString();
                    var entry = new Entry(item.Path,language,Output.Fingerprint(state.Code),Output.Fingerprint(final),
                        cuts.ToArray(),item.Features);
                    if (Restore(final,entry) != state.Code) throw new IOException("Insertion round-trip failed.");
                    entries.Add(entry);
                    handoffs |= item.Features.Any(f => f.Contains("[handoff ", StringComparison.Ordinal));
                    Console.WriteLine($"{language}  {item.Path}");
                    foreach (string feature in item.Features) Console.WriteLine("          " + feature);
                    var bytes = state.Render(final);
                    if (!bytes.AsSpan().SequenceEqual(state.Bytes))
                        changes.Add(new Change(Path.Combine(root,item.Path),state.Bytes,bytes));
                }
            }
        }
        if (entries.Count > 0)
        {
            var content = new Manifest(1,entries.OrderBy(x=>x.Path,StringComparer.Ordinal).ToArray());
            var encoded = Utf8.GetBytes(JsonSerializer.Serialize(content,new JsonSerializerOptions(Json) { WriteIndented = true })
                .ReplaceLineEndings("\n")+"\n");
            if (!encoded.AsSpan().SequenceEqual(previous)) changes.Add(new Change(journal,previous,encoded));
        }
        return entries.Count;
    }

    private static Answer[] Parse(Input[] files, string language)
    {
        static Stream Resource(string name) => typeof(Scripts).Assembly.GetManifestResourceStream("Scripts/"+name)
            ?? throw new IOException("Missing parser resource. Run npm ci --prefix Adapters --ignore-scripts, then rebuild Immuno.");
        bool python = language == "Python";
        string[] resources = language switch
        {
            "Python" => ["parse.py"],
            "TypeScript" => ["parse.mts", "compiler.cjs"],
            _ => ["maps.mts", "tree-sitter.cjs", "tree-sitter.wasm", "tree-sitter-" + language.ToLowerInvariant() + ".wasm"]
        };
        string runtime = "";
        if (language is "Python" or "TypeScript")
        {
            using var reader = new StreamReader(Resource(python ? "runtime.py" : "runtime.ts"));
            runtime = reader.ReadToEnd().ReplaceLineEndings("\n");
        }
        var request = JsonSerializer.Serialize(new { files, language, runtime },Json);
        var staging = Directory.CreateTempSubdirectory("immuno-parser-");
        var created = new List<string>();
        try
        {
            foreach (string name in resources)
            {
                string destination = Path.Combine(staging.FullName,name);
                using var data = Resource(name);
                using var output = new FileStream(destination,FileMode.CreateNew,FileAccess.Write);
                created.Add(destination);
                data.CopyTo(output);
            }
            string executable = python ? (OperatingSystem.IsWindows() ? "python" : "python3") : "node";
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, WorkingDirectory = staging.FullName, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true,
                StandardInputEncoding = Utf8, StandardOutputEncoding = Utf8, StandardErrorEncoding = Utf8
            };
            start.Environment.Remove("NODE_OPTIONS");
            start.Environment.Remove("NODE_PATH");
            if (python) foreach (var arg in new[] {"-I","-S","-B","-X","utf8"}) start.ArgumentList.Add(arg);
            start.ArgumentList.Add(resources[0]);
            using var child = Process.Start(start) ?? throw new IOException("Could not start parser.");
            var result = child.StandardOutput.ReadToEndAsync();
            var errors = child.StandardError.ReadToEndAsync();
            var write = Task.Run(async () => { await child.StandardInput.WriteAsync(request); child.StandardInput.Close(); });
            if (!child.WaitForExit(90000))
            {
                child.Kill();
                throw new IOException("Parser timeout. No changes applied.");
            }
            if (child.ExitCode != 0)
                throw new IOException($"Parser failed ({executable}). {errors.GetAwaiter().GetResult().Trim()}");
            write.GetAwaiter().GetResult();
            return JsonSerializer.Deserialize<Answer[]>(result.GetAwaiter().GetResult(),Json) ?? throw new IOException("No parser result.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new IOException(python ? "Python 3.11+ is required for Python files." : $"Node 24+ is required to parse {language} files.");
        }
        finally
        {
            foreach (var file in created) File.Delete(file);
            if (!staging.EnumerateFileSystemInfos().Any()) staging.Delete();
        }
    }
}
