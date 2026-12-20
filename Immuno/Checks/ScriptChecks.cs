using System.Diagnostics;
using System.Text;

internal static class ScriptChecks
{
    public static void Run(string run, string generator, Automatic.Invoke dotnet, Action<bool,string> check)
    {
        string home = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../.."));
        string root = Path.Combine(run,"Mixed workspace");
        string copy = Path.Combine(run,"Fresh workspace");
        string py = Path.Combine(root,"Python","tickets.py");
        string ts = Path.Combine(root,"TypeScript","tickets.ts");
        string journal = Path.Combine(root,".immuno-sources.json");
        string tsc = Path.Combine(home,"Adapters/node_modules/typescript/bin/tsc");
        if (!File.Exists(tsc)) throw new Exception("Run npm ci --prefix Adapters --ignore-scripts before testing.");
        string Tool(string verb, int expected = 0) => dotnet(expected,null,generator,verb,root);

        string Execute(string tool, string working, params string[] args)
        {
            var p = new ProcessStartInfo(tool) {
                WorkingDirectory = working, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            foreach (var arg in args) p.ArgumentList.Add(arg);
            using var task = Process.Start(p)!;
            var output = task.StandardOutput.ReadToEndAsync();
            var errors = task.StandardError.ReadToEndAsync();
            if (!task.WaitForExit(60000)) { task.Kill(); throw new TimeoutException(tool); }
            if (task.ExitCode != 0) throw new Exception($"{tool} failed. {output.Result} {errors.Result}");
            return output.Result.ReplaceLineEndings("\n").Trim();
        }

        string Python() => Execute(OperatingSystem.IsWindows() ? "python" : "python3",
            Path.GetDirectoryName(py)!, "-I","-B","tickets.py");
        string TypeScript()
        {
            string app = Path.GetDirectoryName(ts)!;
            Execute("node",app,tsc,"-p",".");
            return Execute("node",app,"dist/tickets.js");
        }

        foreach (string dest in new[] {root, copy})
        {
            foreach (string lang in new[] {"Python","TypeScript"})
            {
                var folder = Path.Combine(dest,lang);
                Directory.CreateDirectory(folder);
                foreach (string path in Directory.GetFiles(Path.Combine(home,"Examples",lang)))
                    File.Copy(path,Path.Combine(folder,Path.GetFileName(path)));
            }
            // Force UTF-8 byte, UTF-16 and Unicode code-point offsets to differ.
            string pyFile = Path.Combine(dest,"Python","tickets.py");
            string tsFile = Path.Combine(dest,"TypeScript","tickets.ts");
            string newline = dest == root ? "\r\n" : "\n";
            File.WriteAllText(pyFile,("#!/usr/bin/env python3\n# café 🍏\n" + File.ReadAllText(pyFile)).ReplaceLineEndings(newline));
            File.WriteAllText(tsFile,("// café 🍏\n" + File.ReadAllText(tsFile)).ReplaceLineEndings(newline),new UTF8Encoding(true));
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(pyFile, File.GetUnixFileMode(pyFile) | UnixFileMode.UserExecute);
            string demo = Path.Combine(dest,"CSharp");
            Directory.CreateDirectory(demo);
            foreach (var f in new[] {"Program.cs","TicketDesk.csproj","fixture.txt"})
                File.Copy(Path.Combine(home,"AutoDemo",f),Path.Combine(demo,f));
        }

        var cleanPy = File.ReadAllBytes(py);
        var cleanTs = File.ReadAllBytes(ts);
        string baseline = File.ReadAllText(Path.Combine(home,"Evidence/before.txt")).ReplaceLineEndings("\n").Trim();
        string expected = File.ReadAllText(Path.Combine(home,"Evidence/after.txt")).ReplaceLineEndings("\n")
            .Replace(" | cancelled"," | IMMUNO106").Trim();
        check(Python() == baseline, "Python reproduces the ten original outcomes");
        check(TypeScript() == baseline, "Strict TypeScript reproduces the ten original outcomes");
        Tool("plan");
        Tool("verify",3);
        check(!File.Exists(journal) && cleanPy.SequenceEqual(File.ReadAllBytes(py)) &&
            cleanTs.SequenceEqual(File.ReadAllBytes(ts)), "Script preview and verification do not write");
        string bad = Path.Combine(root,"TypeScript","invalid.ts");
        File.WriteAllText(bad,"function impossible( {");
        Tool("protect",2);
        check(!Directory.Exists(Path.Combine(root,"CSharp",".immuno")) &&
            cleanPy.SequenceEqual(File.ReadAllBytes(py)), "Invalid TypeScript aborts mixed-repo installation before edits");
        File.Delete(bad);

        Tool("protect");
        dotnet(0,null,generator,"protect",copy);
        check(File.Exists(journal) && File.Exists(Path.Combine(root,"CSharp",".immuno","Guard.source")),
            "One command integrates all three languages");
        check(File.ReadAllBytes(journal).SequenceEqual(File.ReadAllBytes(Path.Combine(copy,".immuno-sources.json"))) &&
            File.ReadAllText(py).ReplaceLineEndings("\n") == File.ReadAllText(Path.Combine(copy,"Python","tickets.py")) &&
            File.ReadAllText(ts).ReplaceLineEndings("\n") == File.ReadAllText(Path.Combine(copy,"TypeScript","tickets.ts")),
            "Reproducible script guards and ledger across CRLF, LF and different paths");
        check(Tool("verify").Contains("0 pending") && Tool("protect").Contains("0 changes"),
            "Re-protection is idempotent across three languages");
        check(Python() == expected, "All ten guarded Python outcomes match");
        check(TypeScript() == expected, "All ten guarded TypeScript outcomes match after strict compilation");
        if (!OperatingSystem.IsWindows())
            check(File.GetUnixFileMode(py).HasFlag(UnixFileMode.UserExecute), "Preserve the executable bit");
        var protectedTs = File.ReadAllBytes(ts);
        File.AppendAllText(ts,"\n// local edit");
        Tool("unprotect",2);
        check(File.Exists(journal) && File.ReadAllText(py).Contains("Immuno:managed:v1") &&
            File.ReadAllText(ts).EndsWith("// local edit") && File.ReadAllText(Path.Combine(root,"CSharp","TicketDesk.csproj")).Contains("Immuno.Managed"),
            "Local edits stop rollback across all languages");
        File.WriteAllBytes(ts,protectedTs);
        Tool("unprotect");
        check(!File.Exists(journal) && cleanPy.SequenceEqual(File.ReadAllBytes(py)) &&
            cleanTs.SequenceEqual(File.ReadAllBytes(ts)), "Byte-exact Python and TypeScript rollback including BOM, shebang and emoji");
        check(Python() == baseline && TypeScript() == baseline, "Original behavior returns after unprotect");
    }
}
