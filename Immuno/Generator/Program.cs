using Immuno;

if (args.Length == 0 || args.Contains("--help"))
{
    Console.WriteLine("""
        Immuno | Build-In Defenses for Your Code

        Immuno plan|protect|verify|unprotect REPOSITORY
        Immuno [generate|check|update] REPOSITORY [--out DIRECTORY]
        Protect installs a C# build hook and inserts reversible guards in eligible Python and TypeScript files.
        Run plan first to see affected files. Review the diff and run your application tests afterwards.
        Plan and verify are read-only. Keep .immuno-sources.json. Unprotect before editing guarded scripts.
        Generate is the default. Output is a sibling named REPOSITORY.Immuno.
        Check returns 0 if current or 3 for drift. Update preserves edited files.
        Separate host output must be outside the repository. No target builds run.
        """);
    return args.Length == 0 ? 2 : 0;
}

try
{
    int i = 0;
    bool weave = args[i] is "plan" or "protect" or "verify" or "unprotect";
    string mode = weave || args[i] is "check" or "update" or "generate" ? args[i++] : "generate";
    if (i >= args.Length) throw new ArgumentException("Missing repository path.");
    string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[i++]));
    if (!Directory.Exists(root) || Directory.GetParent(root) == null)
        throw new ArgumentException("Choose an existing repository directory other than a filesystem root.");
    if (weave)
    {
        if (i != args.Length) throw new ArgumentException("Supply one repository folder for this command.");
        Paths.PlainPath(root);
        return Installer.Execute(mode, root, Discovery.Read(root));
    }
    string target = root + ".Immuno";
    if (i + 2 == args.Length && args[i] == "--out") target = Path.GetFullPath(args[i + 1]);
    else if (i != args.Length) throw new ArgumentException("Unexpected arguments. See --help.");
    target = Path.TrimEndingDirectorySeparator(target);
    Paths.PlainPath(root);
    Paths.PlainPath(target);
    if (Paths.Inside(root, target) || Paths.Inside(target, root) || File.Exists(target))
        throw new ArgumentException("Choose a separate directory outside the repository.");

    var scan = Discovery.Read(root);
    Console.WriteLine($"{scan.Projects.Length} C# projects, {scan.Candidates.Length} candidate methods, " +
                      $"{scan.Unsupported} unsupported signatures, {scan.Notes.Length} notes.");
    var files = Render.Files(scan);
    if (!Output.Install(target, files, mode)) return 3;
    Console.WriteLine($"Guide  {Path.Combine(target, "StartHere.html")}");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
    or InvalidOperationException or System.Text.Json.JsonException or NotSupportedException or System.Xml.XmlException)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}
