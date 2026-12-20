using Seedling;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
string FileAt(string name) => Path.Combine(root, name);
T Read<T>(string name) => Data.Read<T>(FileAt($"Seeds/{name}.json"));
Result Teach(Seed task, Example[] bank) =>
    Development.Grow(task, probe => bank.SingleOrDefault(answer => answer.Input.SequenceEqual(probe.Input)));
void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}
void Matches(string name, string source) =>
    Check(File.ReadAllText(FileAt(name)).ReplaceLineEndings() == source.ReplaceLineEndings(),
          $"Regenerate {name} after changing the compiler.");

var seed = Read<Seed>("Event/examples");
var answers = Read<Example[]>("Event/answers");
var cases = Read<Example[]>("Event/unseen");
var result = Teach(seed, answers);
Check(result.Ready && result.Stages.Select(s => s.PossiblePrograms).SequenceEqual([32m, 4m, 2m, 1m]), "Candidate counts");
Check(result.Stages.Select(s => s.Settled).SequenceEqual([5, 20, 22, 24]), "Settled decisions");
Check(result.Stages[0].Groups.Length == 2 && result.Stages[1].Groups.Length == 3, "Roles failed to split");
Check(!result.Stages[0].Table[7][0].Settled, "Matching text concealed two sources");
Matches("Grown/Behavior.cs", Emitter.Source(seed, result.Rules));
Matches("Preview/PartialView.cs", Emitter.PreviewSource(seed, result.Stages[1]));
Check(!Audit.Check(seed, result.Rules, cases).Any(), "Event audit");
int naive = Audit.Check(seed, result.Baseline, cases).Count();
Console.WriteLine($"Event, unseen outputs. First fit {24-naive}/24. Learned 24/24.");
foreach (var stage in result.Stages)
{
    var cells = stage.Table.SelectMany(row => row).ToArray();
    Console.WriteLine($"{stage.Event,-25} {stage.PossiblePrograms,3} programs, " +
        $"{cells.Count(x => x.Status == "value"),2} value, " +
        $"{cells.Count(x => x.Status == "withheld"),2} withheld, {cells.Count(x => !x.Settled),2} pending.");
}

// Exercise two real compiled apps, including all eight input availability patterns.
var masks = new HashSet<int>();
foreach (var row in cases)
{
    Check(Behavior.Apply(row.Input).SequenceEqual(row.Output), "Compiled app");
    var preview = PartialView.Apply(row.Input);
    int mask = Enumerable.Range(0, 3).Sum(i => row.Input[i] is null ? 0 : 1 << i);
    masks.Add(mask);
    for (int role = 0; role < 3; role++)
    {
        var decision = result.Stages[1].Table[mask][role];
        Check(preview[role].State == decision.Status, "Preview state");
        Check(preview[role].Text == (decision.Settled ? row.Output[role] : null), "Preview text");
    }
}
Check(masks.Count == 8, "Missing one or more combinations");
Console.WriteLine("Compiled preview and final C# matched on all 8 availability patterns where settled.");

// Remove any accidental hints in the names or column order.
int permutations = 0;
foreach (int first in Enumerable.Range(0, 3))
foreach (int second in Enumerable.Range(0, 3).Where(i => i != first))
{
    int[] order = [first, second, 3 - first - second];
    Example Swap(Example e) => new(order.Select(i => e.Input[i]).ToArray(), e.Output);
    var anonymous = new Seed(["x", "y", "z"], ["a", "b", "c"], seed.Examples.Select(Swap).ToArray());
    var child = Teach(anonymous, answers.Select(Swap).ToArray());
    Check(child.Ready && !Audit.Check(anonymous, child.Rules, cases.Select(Swap).ToArray()).Any(), "Column order");
    permutations++;
}
Console.WriteLine($"Passed {permutations} anonymous input permutations.");

var dispatch = Read<Seed>("Dispatch/examples");
var other = Teach(dispatch, Read<Example[]>("Dispatch/answers"));
Check(other.Ready && !Audit.Check(dispatch, other.Rules, Read<Example[]>("Dispatch/unseen")).Any(), "Dispatch");
Console.WriteLine("Dispatch recovered a different rule set. Passed 8/8 unseen outputs.");
Counterfactuals.Run(seed);

// Expose a failure outside the allowed language. Both sources of names
// disappear, and this different owner also wants the room hidden.
var conflict = Audit.Check(seed, result.Rules, Read<Example[]>("Event/extra-condition")).Single();
Check(conflict is { Output: "Room sign", Expected: null, Actual: "TERRACE" }, "Missed the counterexample");
Console.WriteLine("The extra two-source condition was correctly caught by the independent audit.");

var revision = Revision.Propose(seed, result, Read<Example[]>("Event/extra-condition"));
Matches("Revised/Behavior.cs", Emitter.Source(seed, revision.Rules));
var different = revision.Differences.Single();
Check(different.Output == "Room sign" && different.ChangedMasks.SequenceEqual([4]), "Revision scope");
Check(different.NewInfluences.Single() == new Influence("Registration", 4, 5, "withheld", "value"),
      "Missed a disclosure through presence alone");
Check(!Influence.Find(seed, result.Rules[2], result.Rules[2]).Any(), "False alarm on unchanged sign");
string?[] absent = [null, null, "Terrace"], present = ["Ari Park", null, "Terrace"];
Check(Behavior.Apply(absent)[2] == Behavior.Apply(present)[2], "Old sign used registration");
Check(Revised.Behavior.Apply(absent)[2] is null && Revised.Behavior.Apply(present)[2] == "TERRACE",
      "Expected compiled witness for registration visibility");
Console.WriteLine("Warning confirmed in compiled revision. The sign reveals registration presence on masks 4 and 5.");
var fresh = Read<Example[]>("Event/revised-unseen");
Check(!Audit.Check(seed, revision.Rules, fresh).Any(), "Revised audit");
int changes = 0;
foreach (var row in fresh)
{
    var after = Revised.Behavior.Apply(row.Input);
    Check(after.SequenceEqual(row.Output), "Compiled revision");
    var before = Behavior.Apply(row.Input);
    changes += after.Where((value, i) => value != before[i]).Count();
}
Check(changes == 1, "Expected only the room-only sign to change.");
Console.WriteLine("Compiled revision passed 24/24 fresh outputs and changed 1/24 decisions.");

void Reject(params Example[] request)
{
    try { Revision.Propose(seed, result, request); }
    catch (InvalidDataException) { return; }
    throw new Exception("Accepted a revision outside the allowed scope.");
}
Reject(new Example([null, null, "Gallery"], ["BEA", null, null]));
Reject(new Example(["Jin Park", "Bea Costa", "Gallery"], [null, "JIN", "BEA · GALLERY"]));
Reject(new Example(["Jin Park", null, "Gallery"], [null, "JIN", null]));

Check(Teach(seed, []).Status == "Needs answer", "Guessing without evidence");
var inconsistent = Development.Grow(seed, p => new Example(p.Input, ["IMPOSSIBLE", null, null]));
Check(!inconsistent.Ready && inconsistent.Stages[^1].PossiblePrograms == 0, "Contradictory evidence");
var unsupported = new Seed(["x"], ["y"], [new Example(["red"], ["blue"])]);
Check(Teach(unsupported, []).Status == "No fit", "Unsupported example");
var shortName = new Seed(["x"], ["y"], [new Example(["Mira"], ["MIRA"])]);
var changed = Teach(shortName, [new Example(["Delta Quartz"], ["DELTA"])]);
Check(changed.Ready && changed.Rules.Single().Left.Piece == Piece.First, "Text probe");
var stuck = new Seed(["x"], ["y"], [new Example([""], [""])]);
Check(Development.Grow(stuck, p => new Example(p.Input, ["Delta"])).Ready, "Empty string");
var indistinct = new Seed(["x"], ["y"], [new Example(["Delta Quartz"], ["Delta"])]);
Check(Teach(indistinct, []).Ready, "Single answer should need no probes");
var tie = new Seed(["x", "y"], ["z"],
    [new Example(["Delta Quartz", "Delta Quartz"], ["Delta Quartz / Delta Quartz"])]);
var unresolved = Development.Grow(tie, p => new Example(p.Input, [null]));
Check(unresolved.Status == "Ambiguous", "A tie survived all probes. The solver should stop.");
if (args is ["--replay", var file]) Data.Write(file, Replay.Capture(result, revision, cases));
Console.WriteLine("All checks passed.");
