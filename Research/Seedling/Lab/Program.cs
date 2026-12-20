using System.Text.Json;
using Seedling;

if (args.Length == 0 || args.Contains("--help"))
{
    Console.WriteLine("dotnet run --project Lab -- Seeds/Event [--teach | --blind] [--preview N | --revise FILE] [--preserve-sources] [--audit FILE] [--out NEW_FOLDER]");
    Console.WriteLine("Use --preserve-sources to reject revisions that expose a previously unrelated field's presence.");
    Console.WriteLine("Use --preview N for a partial app after at most N answers.");
    Console.WriteLine("Use --teach to answer in person, --blind to see what remains unknown.");
    return 0;
}

try
{
    var path = args[0];
    string? output = null;
    int? limit = null;
    string? audit = null;
    string? change = null;
    bool teach = args.Contains("--teach"), blind = args.Contains("--blind");
    bool preserve = args.Contains("--preserve-sources");
    if (teach && blind) throw new ArgumentException("Choose one teaching mode.");
    for (int i = 1; i < args.Length; i++)
    {
        if (args[i] is "--teach" or "--blind" or "--preserve-sources") continue;
        if (args[i] == "--preview" && i + 1 < args.Length && int.TryParse(args[i+1], out int n) && n >= 0)
        {
            limit = n;
            i++;
        }
        else if (args[i] == "--out" && i + 1 < args.Length) output = args[++i];
        else if (args[i] == "--audit" && i + 1 < args.Length) audit = args[++i];
        else if (args[i] == "--revise" && i + 1 < args.Length) change = args[++i];
        else throw new ArgumentException("Unexpected argument. Use --help.");
    }

    if (preserve && change is null) throw new ArgumentException("--preserve-sources requires --revise.");
    if (limit.HasValue && (audit != null || change != null))
        throw new ArgumentException("Audits and revisions require a complete app.");
    if (output != null && (Directory.Exists(output) || File.Exists(output)))
        throw new ArgumentException("Choose a new output path to keep earlier builds intact.");

    var seed = Data.Read<Seed>(Path.Combine(path, "examples.json"));
    seed.Validate();
    var file = Path.Combine(path, "answers.json");
    var replies = !teach && !blind && File.Exists(file) ? Data.Read<Example[]>(file) : [];
    foreach (var reply in replies) seed.Check(reply);
    var used = new List<Example>();

    Example? Ask(Probe probe)
    {
        if (used.Count == limit) return null;
        Console.WriteLine($"\n{probe.Change}. Worst case: {probe.WorstCase} programs remain.");
        Console.WriteLine("Input  " + JsonSerializer.Serialize(probe.Input));
        Example? answer;
        if (teach)
        {
            Console.WriteLine("Enter a JSON array in this order, or press Enter to stop.");
            Console.WriteLine(string.Join(" | ", seed.Outputs));
            var line = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(line)) return null;
            answer = new Example(probe.Input, JsonSerializer.Deserialize<string?[]>(line) ?? []);
        }
        else
        {
            answer = replies.SingleOrDefault(row => row.Input.SequenceEqual(probe.Input));
        }

        if (answer != null)
        {
            used.Add(answer);
            Console.WriteLine("Answer " + JsonSerializer.Serialize(answer.Output));
        }
        return answer;
    }

    var result = Development.Grow(seed, Ask);
    Console.WriteLine("\nGrowth history");
    foreach (var step in result.Stages)
        Console.WriteLine($"{step.Event,-26} {step.PossiblePrograms,5} program(s)   {step.Settled}/{step.Cells} settled   " +
            string.Join(" | ", step.Groups.Select(group => string.Join(" + ", group))));

    Console.WriteLine($"\n{result.Status}");
    bool preview = limit.HasValue && result.Stages[^1].PossiblePrograms > 0;
    if (!result.Ready && !preview)
    {
        Console.WriteLine("No application emitted. Supply more evidence or revise the allowed operations.");
        return 3;
    }

    for (int i = 0; i < result.Rules.Length; i++)
        Console.WriteLine($"{seed.Outputs[i]} = {result.Rules[i].Describe(seed)}");

    Revision? revision = null;
    if (change != null)
    {
        var request = Data.Read<Example[]>(change);
        revision = Revision.Propose(seed, result, request);
        foreach (var diff in revision.Differences)
        {
            Console.WriteLine($"Revision to {diff.Output} requires any of [{string.Join(", ", diff.RequireAnyOf)}]. " +
                              $"Changed masks [{string.Join(", ", diff.ChangedMasks)}].");
            foreach (var effect in diff.NewInfluences)
                Console.WriteLine($"Warning. {diff.Output} can reveal presence of {effect.Input}. " +
                    $"Mask {effect.Without} gives {effect.WithoutResult}, mask {effect.With} gives {effect.WithResult}.");
        }
        if (preserve && revision.Differences.Any(diff => diff.NewInfluences.Length > 0))
        {
            Console.Error.WriteLine("New source influence detected. Revision export stopped.");
            return 5;
        }
    }

    if (audit != null)
    {
        var challenges = Data.Read<Example[]>(audit);
        var failure = Audit.Check(seed, revision?.Rules ?? result.Rules, challenges).FirstOrDefault();
        if (failure is not null)
        {
            Console.Error.WriteLine($"Audit stopped export at row {failure.Row}, {failure.Output}.");
            Console.Error.WriteLine($"Expected {failure.Expected ?? "[withheld]"}, got {failure.Actual ?? "[withheld]"}.");
            return 4;
        }
        Console.WriteLine($"Passed all {challenges.Length} audit cases.");
    }

    if (output != null)
    {
        if (preview) Emitter.WritePreview(output, seed, result.Stages[^1]);
        else Emitter.WriteApp(output, seed, result, revision);
        if (revision != null) Data.Write(Path.Combine(output, "revision.json"), revision.Differences);
        Data.Write(Path.Combine(output, "history.json"), result.Stages);
        Data.Write(Path.Combine(output, "answers-used.json"), used);
        Console.WriteLine($"Generated an independent .NET 8 {(preview ? "preview" : "application")} in {output}");
    }
    return 0;
}
catch (Exception error) when (error is JsonException or IOException or InvalidDataException
                              or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}
