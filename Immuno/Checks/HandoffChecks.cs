using static ScriptChecks;

internal static class HandoffChecks
{
    // The expected relationship lives here, outside the application and its adapters.
    // The last column counts worker entries. A late check cannot masquerade as an early stop.
    private static IEnumerable<string> Expected(bool guarded)
    {
        int[] ids = [42, 99];
        foreach (int selected in ids)
        foreach (int delivered in ids)
        foreach (int lookup in ids)
        {
            var result = guarded && selected != delivered ? "IMMUNO107 | 0"
                : guarded && delivered != lookup ? "IMMUNO101 | 1"
                : lookup == 42 ? "Mira | 1" : "Leo | 1";
            yield return $"{selected} {delivered} {lookup} | {result}";
        }
        yield return guarded ? "reassigned | IMMUNO107 | 0" : "reassigned | Leo | 1";
        yield return "redirect | Leo | 1";
        yield return guarded ? "merged | IMMUNO107 | 0" : "merged | Leo | 1";
        yield return "upstream | Leo | 1";
        yield return "fresh | Mira | 1";
    }

    private static IEnumerable<string> ExpectedResolutions(bool guarded)
    {
        string Stop(string name, string original) =>
            name + " | " + (guarded ? "IMMUNO107 | 0" : original + " | 1");
        yield return "unchanged | Mira | 1";
        yield return Stop("unrelated source", "Leo");
        yield return Stop("wrong key", "Leo");
        yield return Stop("wrong default", "Leo");
        yield return "recorded merge | Leo | 1";
        yield return Stop("other operation", "Leo");
        yield return Stop("stale original", "Mira");
        yield return Stop("wrong target", "Ari");
        yield return Stop("second hop", "Ari");
        yield return "one hop | Leo | 1";
        yield return guarded ? "worker switch | IMMUNO101 | 1" : "worker switch | Ari | 1";
        yield return "new request | Ari | 1";
        yield return Stop("revoked", "Leo");
        yield return Stop("outdated delivery", "Leo");
        // A wrong record that agrees with delivery is deliberately undetectable.
        yield return "bad record | Ari | 1";
        yield return "fresh | Mira | 1";
    }

    public static void Run(string run, string generator, Automatic.Invoke dotnet, Action<bool,string> check,
        bool printResults = false, bool resolutions = false)
    {
        string home = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../.."));
        var scenario = resolutions ? "Resolutions" : "Handoffs";
        string app = Directory.CreateDirectory(Path.Combine(run,"Operation " + scenario)).FullName;
        var files = Directory.GetFiles(Path.Combine(home,scenario))
            .Where(path => Path.GetExtension(path) is ".cs" or ".csproj" or ".py" or ".ts" or ".rs" or ".java")
            .ToDictionary(path => Path.Combine(app,Path.GetFileName(path)), File.ReadAllBytes);
        foreach (var file in files) File.WriteAllBytes(file.Key,file.Value);
        bool Original() => files.All(f => f.Value.SequenceEqual(File.ReadAllBytes(f.Key))) &&
            !File.Exists(Path.Combine(app,".immuno-sources.json")) && !Directory.Exists(Path.Combine(app,".immuno"));
        string Tool(string mode) => dotnet(0,null,generator,mode,app);

        void Compare(bool guarded)
        {
            var expected = (resolutions ? ExpectedResolutions(guarded) : Expected(guarded)).ToArray();
            var state = guarded ? "guarded" : "original";
            void Match(string lang, string output)
            {
                var rows = output.ReplaceLineEndings("\n").Split('\n').Where(line => line.Contains(" | ")).ToArray();
                if (!rows.SequenceEqual(expected))
                    throw new Exception($"{lang} {state} mismatch.\nExpected:\n{string.Join('\n',expected)}\nActual:\n{output}");
                check(true,$"{lang} {state} {scenario.ToLowerInvariant()} match all {rows.Length} outcomes and worker counts");
                if (printResults && lang == "C#")
                {
                    Console.WriteLine(resolutions ? "Scenario | Result | Worker calls"
                        : "Input, delivery, lookup or control | Result | Worker calls");
                    foreach (var row in rows) Console.WriteLine(row);
                }
            }
            Match("C#",dotnet(0,null,"run","--project",Path.Combine(app,"Desk.csproj"),"-c","Release"));
            Match("Python",Execute(OperatingSystem.IsWindows() ? "python" : "python3",app,"-I","-B","desk.py"));
            Execute("node",app,Path.Combine(home,"Adapters/node_modules/typescript/bin/tsc"),
                "--strict","--target","es2022","--module","commonjs","--outDir","dist","desk.ts");
            Match("TypeScript",Execute("node",app,"dist/desk.js"));
            Match("Java",Java(Path.Combine(app,"Desk.java")));
            var binary = Path.Combine(app,OperatingSystem.IsWindows() ? "desk-rs.exe" : "desk-rs");
            Execute("rustc",app,"--edition=2024","-Dwarnings","desk.rs","-o",binary);
            Match("Rust",Execute(binary,app));
        }

        Compare(false);
        var plan = Tool("plan");
        if (printResults) Console.WriteLine(plan.TrimEnd());
        check(Original() && plan.Split("IMMUNO107").Length == (resolutions ? 21 : 11) && plan.Contains("legitimate merge"),
            $"Preview explains {(resolutions ? "twenty" : "ten")} possible handoffs and warns about redirects without writing");
        if (resolutions)
            check(plan.Split("resolved via ").Length == 6 && plan.Split("strict original").Length == 11,
                "Only one lookup per language can change the expected ID");
        Tool("protect");
        check(Tool("verify").Contains("0 pending") && Tool("protect").Contains("0 changes."),
            "Handoff checks verify and reinstall without drift");
        Compare(true);
        var build = Path.Combine(app,"obj/Release/net8.0/Immuno/Desk");
        var report = File.ReadAllLines(Path.Combine(build,"coverage.txt"));
        if (resolutions)
        {
            check(report.Count(x => x.StartsWith("PROTECTED ") && x.Contains("IMMUNO107")) == 4 &&
                report.Count(x => x.Contains("strict original")) == 2 &&
                report.Single(x => x.Contains("resolved via Links")).Contains("Desk.Open"),
                "Build confirms the ID map and keeps both mismatched lookups strict");
            // Three existing lookups in each fixture. Count generated sites too.
            var emitted = Directory.GetFiles(build,"Source*.immuno.cs").Single();
            check(files.Keys.Where(p => !p.EndsWith(".csproj")).All(p =>
                File.ReadAllText(p.EndsWith(".cs") ? emitted : p).ToLowerInvariant()
                    .Split("links.get").Length == 4), "No adapter emits a second ID lookup");
        }
        else
            check(report.Count(x => x.StartsWith("PROTECTED ") && x.Contains("IMMUNO107")) == 2 &&
                report.Any(x => x.StartsWith("SKIPPED ") && x.Contains("Desk.Redirect")),
                "Build confirms both handoffs and leaves an arithmetic redirect alone");
        Tool("unprotect");
        check(Original(), "All handoff sources and project files restored byte for byte");
    }
}
