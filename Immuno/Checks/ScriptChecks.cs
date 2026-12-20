using System.Diagnostics;
using System.Text;

internal static class ScriptChecks
{
    internal static string Execute(string tool, string working, params string[] args)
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

    internal static string Java(string source)
    {
        var jdk = Environment.GetEnvironmentVariable("JAVA_HOME");
        var binary = string.IsNullOrEmpty(jdk) ? "java" :
            Path.Combine(jdk, "bin", OperatingSystem.IsWindows() ? "java.exe" : "java");
        return Execute(binary,Path.GetDirectoryName(source)!,Path.GetFileName(source));
    }

    public static void Run(string run, string generator, Automatic.Invoke dotnet, Action<bool,string> check)
    {
        string home = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../.."));
        string root = Path.Combine(run,"Mixed workspace");
        string copy = Path.Combine(run,"Fresh workspace");
        string py = Path.Combine(root,"Python","tickets.py");
        string ts = Path.Combine(root,"TypeScript","tickets.ts");
        string java = Path.Combine(root,"Java","TicketDesk.java");
        string rust = Path.Combine(root,"Rust","tickets.rs");
        string journal = Path.Combine(root,".immuno-sources.json");
        string tsc = Path.Combine(home,"Adapters/node_modules/typescript/bin/tsc");
        if (!File.Exists(tsc)) throw new Exception("Run npm ci --prefix Adapters --ignore-scripts before testing.");
        string Tool(string verb, int expected = 0) => dotnet(expected,null,generator,verb,root);

        string Python() => Execute(OperatingSystem.IsWindows() ? "python" : "python3",
            Path.GetDirectoryName(py)!, "-I","-B","tickets.py");
        string TypeScript()
        {
            string app = Path.GetDirectoryName(ts)!;
            Execute("node",app,tsc,"-p",".");
            return Execute("node",app,"dist/tickets.js");
        }
        string Rust(string? source = null)
        {
            var binary = Path.Combine(run,OperatingSystem.IsWindows() ? "tickets.exe" : "tickets");
            Execute("rustc",root,"--edition=2024","-Dwarnings",source ?? rust,"-o",binary);
            return Execute(binary,root);
        }

        foreach (string dest in new[] {root, copy})
        {
            foreach (string lang in new[] {"Python","TypeScript","Java","Rust"})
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
            foreach (var path in new[] { Path.Combine(dest,"Java","TicketDesk.java"), Path.Combine(dest,"Rust","tickets.rs") })
                File.WriteAllText(path,("// café 🍏\n" + File.ReadAllText(path)).ReplaceLineEndings(newline));
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(pyFile, File.GetUnixFileMode(pyFile) | UnixFileMode.UserExecute);
            string demo = Path.Combine(dest,"CSharp");
            Directory.CreateDirectory(demo);
            foreach (var f in new[] {"Program.cs","TicketDesk.csproj","fixture.txt"})
                File.Copy(Path.Combine(home,"AutoDemo",f),Path.Combine(demo,f));
        }

        var cleanPy = File.ReadAllBytes(py);
        var cleanTs = File.ReadAllBytes(ts);
        var cleanJava = File.ReadAllBytes(java);
        var cleanRust = File.ReadAllBytes(rust);
        string Saved(string scenario) => File.ReadAllText(Path.Combine(home,"Evidence",scenario+".txt")).ReplaceLineEndings("\n").Trim();
        string baseline = File.ReadAllText(Path.Combine(home,"Evidence/before.txt")).ReplaceLineEndings("\n").Trim();
        string expected = File.ReadAllText(Path.Combine(home,"Evidence/after.txt")).ReplaceLineEndings("\n")
            .Replace(" | cancelled"," | IMMUNO106").Trim();
        check(Python() == baseline, "Python reproduces the ten original outcomes");
        check(TypeScript() == baseline, "Strict TypeScript reproduces the ten original outcomes");
        check(Java(java) == Saved("java-before"), "Java reproduces the six original outcomes");
        check(Rust() == Saved("rust-before"), "Rust reproduces the six original outcomes");
        string plan = Tool("plan");
        check(plan.Contains("Java/TicketDesk.java") && plan.Contains("Rust/tickets.rs"), "Plan reports the new map lookups");
        Tool("verify",3);
        check(!File.Exists(journal) && cleanPy.SequenceEqual(File.ReadAllBytes(py)) &&
            cleanTs.SequenceEqual(File.ReadAllBytes(ts)) && cleanJava.SequenceEqual(File.ReadAllBytes(java)) &&
            cleanRust.SequenceEqual(File.ReadAllBytes(rust)), "Preview and verification do not write");
        foreach (var (file,code) in new[] { ("invalid.ts","function impossible( {"), ("Invalid.java","class Invalid {"),
                                           ("invalid.rs","fn broken( {") })
        {
            string bad = Path.Combine(root,file);
            File.WriteAllText(bad,code);
            Tool("protect",2);
            check(!Directory.Exists(Path.Combine(root,"CSharp",".immuno")) && !File.Exists(journal) &&
                cleanPy.SequenceEqual(File.ReadAllBytes(py)) && cleanJava.SequenceEqual(File.ReadAllBytes(java)) &&
                cleanRust.SequenceEqual(File.ReadAllBytes(rust)), $"{file} aborts mixed-repo installation before edits");
            File.Delete(bad);
        }

        Tool("protect");
        dotnet(0,null,generator,"protect",copy);
        check(File.Exists(journal) && File.Exists(Path.Combine(root,"CSharp",".immuno","Guard.source")),
            "One command integrates all five languages");
        check(File.ReadAllBytes(journal).SequenceEqual(File.ReadAllBytes(Path.Combine(copy,".immuno-sources.json"))) &&
            File.ReadAllText(py).ReplaceLineEndings("\n") == File.ReadAllText(Path.Combine(copy,"Python","tickets.py")) &&
            File.ReadAllText(ts).ReplaceLineEndings("\n") == File.ReadAllText(Path.Combine(copy,"TypeScript","tickets.ts")) &&
            File.ReadAllText(java).ReplaceLineEndings("\n") == File.ReadAllText(Path.Combine(copy,"Java","TicketDesk.java")) &&
            File.ReadAllText(rust).ReplaceLineEndings("\n") == File.ReadAllText(Path.Combine(copy,"Rust","tickets.rs")),
            "Reproducible guards and ledger across CRLF, LF and different paths");
        check(Tool("verify").Contains("0 pending") && Tool("protect").Contains("0 changes"),
            "Re-protection is idempotent across five languages");
        check(Python() == expected, "All ten guarded Python outcomes match");
        check(TypeScript() == expected, "All ten guarded TypeScript outcomes match after strict compilation");
        check(Java(java) == Saved("java-after"), "Java blocks the substituted key and a caught violation");
        check(Rust() == Saved("rust-after"), "Rust returns Err or None before the wrong lookup and permits a fresh call");
        if (!OperatingSystem.IsWindows())
            check(File.GetUnixFileMode(py).HasFlag(UnixFileMode.UserExecute), "Preserve the executable bit");
        foreach (var path in new[] {ts,java,rust})
        {
            var saved = File.ReadAllBytes(path);
            File.AppendAllText(path,"\r\n// local edit");
            Tool("unprotect",2);
            check(File.Exists(journal) && File.ReadAllText(py).Contains("Immuno:managed:v1") &&
                File.ReadAllText(path).EndsWith("// local edit") && File.ReadAllText(Path.Combine(root,"CSharp","TicketDesk.csproj")).Contains("Immuno.Managed"),
                $"Local edits to {Path.GetFileName(path)} stop the entire rollback");
            File.WriteAllBytes(path,saved);
        }
        Tool("unprotect");
        check(!File.Exists(journal) && cleanPy.SequenceEqual(File.ReadAllBytes(py)) &&
            cleanTs.SequenceEqual(File.ReadAllBytes(ts)) && cleanJava.SequenceEqual(File.ReadAllBytes(java)) &&
            cleanRust.SequenceEqual(File.ReadAllBytes(rust)), "Byte-exact rollback including BOM, shebang and emoji");
        check(Python() == baseline && TypeScript() == baseline && Java(java) == Saved("java-before") && Rust() == Saved("rust-before"),
            "Original behavior returns after unprotect");

        // A second selector or a nested lookup cannot reliably be tied to the caller's choice.
        string maps = Directory.CreateDirectory(Path.Combine(run,"Map parameters")).FullName;
        string j = Path.Combine(maps,"Lookup.java");
        string r = Path.Combine(maps,"lookup.rs");
        File.WriteAllText(j,"""
            import java.util.Map;
            class Lookup {
                final Map<Long, String> records = Map.of(42L, "Mira", 99L, "Leo");
                final Long delivery = 99L;
                String forward(long id) { return this.direct(delivery == null ? id : delivery); }
                String direct(long id) { return records.get(id); }
                String direct(String key) { return key; }
                static String read(Map<Long, String> records, long id) {
                    return records.get(id == 42 ? 99L : id);
                }
                static String redirect(Map<Long, String> records, long id, long other) {
                    return records.get(other);
                }
                public static void main(String[] args) {
                    var records = Map.of(42L, "Mira", 99L, "Leo");
                    try { System.out.print(read(records, 42)); }
                    catch (SecurityException ex) { System.out.print(ex.getMessage()); }
                    System.out.print(" " + read(records, 99) + " " + redirect(records, 42, 99));
                    System.out.print(" " + new Lookup().forward(42));
                }
            }
            """);
        File.WriteAllText(r,"""
            use std::collections::BTreeMap;
            struct Desk { records: BTreeMap<i64, String>, delivery: Option<i64> }
            impl Desk {
                fn direct(&self, id: i64) -> Option<&String> { self.records.get(&id) }
                fn forward(&self, id: i64) -> Option<&String> { self.direct(self.delivery.unwrap_or(id)) }
                fn different(&self, user: i64) -> Option<&String> { self.direct(self.delivery.unwrap_or(user)) }
            }
            fn read(records: &BTreeMap<i64, String>, id: i64) -> Option<&String> {
                records.get(&(if id == 42 { 99 } else { id }))
            }
            fn delayed(records: &BTreeMap<i64, String>, id: i64) -> Option<&String> {
                let lookup = || records.get(&(id + 57));
                lookup()
            }
            fn main() {
                let records = BTreeMap::from([(42, "Mira".into()), (99, "Leo".into())]);
                assert!(read(&records, 42).is_none());
                assert_eq!(read(&records, 99).unwrap(), "Leo");
                assert_eq!(delayed(&records, 42).unwrap(), "Leo");
                let desk = Desk { records, delivery: Some(99) };
                assert!(desk.forward(42).is_none());
                assert_eq!(desk.forward(99).unwrap(), "Leo");
                assert_eq!(desk.different(42).unwrap(), "Leo");
            }
            """);
        var report = dotnet(0,null,generator,"protect",maps);
        check(report.Contains("redirect at line") && report.Contains("no unique numeric selector") &&
            report.Contains("delayed at line") && report.Contains("lookup inside closure"),
            "Ambiguous selectors and lookups inside closures are reported and skipped");
        check(Java(j) == "IMMUNO101 Leo Leo Leo", "Java guards a long key and skips redirects to overloaded workers");
        check(Rust(r) == "", "Rust guards a borrowed value and an Option handoff, skipping a closure and different IDs");
        dotnet(0,null,generator,"unprotect",maps);
    }
}
