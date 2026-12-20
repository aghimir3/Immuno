using System.Text;

internal static class Automatic
{
    public delegate string Invoke(int exit, string? input, params string[] args);

    public static void Run(string run, string generator, Invoke dotnet, Action<bool,string> check)
    {
        string app = Path.Combine(run, "Existing desk");
        string twin = Path.Combine(run, "Second desk");
        string original = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../AutoDemo"));
        string project = Path.Combine(app,"TicketDesk.csproj");
        string source = Path.Combine(app,"Program.cs");
        string support = Path.Combine(app,".immuno");
        string intermediate = Path.Combine(app,"obj/Release/net8.0/Immuno/TicketDesk");
        string Call(string verb, int status = 0) => dotnet(status, null, generator, verb, app);
        string Execute() => dotnet(0,null,"run","--project",project,"-c","Release");
        foreach (string location in new[] { app,twin })
        {
            Directory.CreateDirectory(location);
            foreach (string file in new[] { "TicketDesk.csproj", "Program.cs", "fixture.txt" })
                File.Copy(Path.Combine(original,file),Path.Combine(location,file));
        }
        var baseline = Execute();
        var projectBefore = File.ReadAllBytes(project);
        var sourceBefore = File.ReadAllBytes(source);
        var legacy = File.ReadAllText(project).Replace("</Project>",
            "  <Import Project=\".legacy/Legacy.targets\" Label=\"Legacy.Managed.v1\" />\n</Project>");
        File.WriteAllText(project,legacy);
        Call("protect",2);
        check(!Directory.Exists(support) && File.ReadAllText(project) == legacy,
            "An earlier managed hook is preserved without installing a second hook");
        File.WriteAllBytes(project,projectBefore);
        check(baseline.Contains("Changed delivery | Leo") && baseline.Contains("Unselected file | Synthetic file content"),
            "Unmodified application demonstrates the two unguarded reads");
        Call("plan");
        Call("verify",3);
        check(!Directory.Exists(support) && projectBefore.SequenceEqual(File.ReadAllBytes(project)),
            "Plan and verify are read-only");
        Call("protect");
        dotnet(0,null,generator,"protect",twin);
        var files = Directory.GetFiles(support);
        check(files.Length == 3 && files.Append(project).All(file =>
            File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(Path.Combine(twin,Path.GetRelativePath(app,file))))),
            "Identical hooks in two independent checkouts with spaces in the paths");
        check(Call("protect").Contains("0 changes.") && Call("verify").Contains("0 pending"),
            "Installation is idempotent and verifiable");
        var guarded = Execute();
        foreach (string expected in new[] {
            "Original selection | Mira", "Changed delivery | IMMUNO101", "Catch and continue | IMMUNO102",
            "Other job | Leo", "Change during rendering | IMMUNO105", "Fresh request | Updated",
            "Cancel before release | cancelled", "Unselected file | IMMUNO103",
            "Change input array | IMMUNO104", "Normal delegate | READY" })
            check(guarded.Contains(expected), expected);
        string report = Path.Combine(intermediate, "coverage.txt");
        check(File.ReadAllLines(report).Count(line=>line.StartsWith("PROTECTED ")) == 7 &&
            sourceBefore.SequenceEqual(File.ReadAllBytes(source)), "Real build covered seven methods without source edits");

        string extra = Path.Combine(app, "New.cs");
        File.WriteAllText(extra, """
            using System.IO;
            public static class Extra
            {
                public static string More(string x) => File.ReadAllText(x);
                public static string Unclear(int a, int b) => a.ToString();
            }
            public class Writer
            {
                private readonly System.Collections.Generic.Dictionary<int, string> items = new();
                public int? Delivery { get; set; }
                public string Forward(int id) => Save(Delivery ?? id);
                public string Save(int id) { items[id] = "updated"; return "ok"; }
            }
            """);
        dotnet(0,null,"build",project,"-c","Release","-v:q");
        var coverage = File.ReadAllText(report);
        check(coverage.Contains("Extra.More") && coverage.Contains("SKIPPED") && coverage.Contains("Extra.Unclear"),
            "Next build includes new methods and reports an ambiguous boundary");
        check(coverage.Contains("Writer.Save | selector") &&
            coverage.Contains("Writer.Forward | no direct read or supported handoff"),
            "A write-only worker does not imply a read handoff");

        var rule = Path.Combine(support,"Guard.source");
        var old = File.ReadAllBytes(rule);
        File.AppendAllText(rule,"// local change");
        Call("verify",2);
        Call("unprotect",2);
        check(File.ReadAllText(rule).EndsWith("// local change") && File.ReadAllText(project).Contains("Immuno.Managed"),
            "Edited support files stop verify and rollback without destructive changes");
        File.WriteAllBytes(rule,old);
        Call("unprotect");
        check(!Directory.Exists(support) && projectBefore.SequenceEqual(File.ReadAllBytes(project)) &&
            File.Exists(extra) && Execute() == baseline, "Removal restores original bytes and original executable behavior");

        var empty = Path.Combine(run,"Empty");
        check(dotnet(4,null,generator,"protect",empty).Contains("No protection installed") &&
            !Directory.Exists(Path.Combine(empty,".immuno")), "Unsupported repository is left untouched");

        var shape = Path.Combine(run, "Short project");
        Directory.CreateDirectory(shape);
        var shortProject = Path.Combine(shape, "Short.csproj");
        File.WriteAllText(shortProject,"<Project Sdk=\"Microsoft.NET.Sdk\" />\r\n",new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(shape, "X.cs"), "public static class X { public static string F(string x) => x; }");
        byte[] shortBefore=File.ReadAllBytes(shortProject);
        dotnet(0,null,generator,"protect",shape);
        dotnet(0,null,generator,"unprotect",shape);
        check(shortBefore.SequenceEqual(File.ReadAllBytes(shortProject)), "Short project and UTF-8 BOM round trip");
    }
}
