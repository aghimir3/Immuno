using Demo;

// No arguments runs the complete tour. Use "pick" for your own scenario.
string command = args.FirstOrDefault() ?? "all";
if (command == "pick")
{
    var immuno = SampleWorkspace.Create();
    int split = Array.IndexOf(args, "--deliver");
    var chosen = args.Skip(3).TakeWhile(s => s != "--deliver").ToArray();
    var delivered = split < 0 ? Array.Empty<string>() : args[(split + 1)..];
    if (chosen.Length == 0 || (split >= 0 && (split < 4 || delivered.Length == 0))
        || !chosen.Concat(delivered).All(s => int.TryParse(s, out _)))
    {
        Console.Error.WriteLine("Usage: pick <Mira|Leo> <feature> <IDs> [--deliver <IDs>]");
        return 2;
    }

    var job = immuno.Select(args[1], args[2], chosen.Select(int.Parse).ToArray());
    if (split < 0)
    {
        Scenarios.Show("Your selection", job, job.Run());
    }
    else
    {
        var attempt = job.Deliver(delivered.Select(int.Parse).ToArray());
        var output = attempt != null && job.Execute(attempt) ? job.Publish(attempt) : null;
        Scenarios.Show("Your selection and queue delivery", job, output);
    }
    return 0;
}

if (command == "list")
{
    Console.WriteLine("Available features: " + string.Join(", ", SampleWorkspace.Create().Actions));
    Console.WriteLine("Sample access: Mira [42, 99], Leo [99]");
    return 0;
}

if (command is "all" or "selection") Scenarios.Selection();
if (command is "all" or "revocation") Scenarios.Revocation();
if (command is "all" or "timeout") Scenarios.Timeout();
if (command is "all" or "selection" or "revocation" or "timeout") return 0;

Console.Error.WriteLine("Commands: all | selection | revocation | timeout | list | pick");
return 2;
