namespace Seedling;

// Outputs with the same observed history share one population of programs.
// They are free to split. No output is permanently tied to its neighbor.
public sealed record Group(int[] Roles, Rule[] Candidates)
{
    public IEnumerable<Group> Learn(Example row)
    {
        foreach (var part in Roles.GroupBy(index => row.Output[index]))
        {
            var survivors = Candidates.Where(r => r.Predict(row.Input) == part.Key).ToArray();
            yield return new Group(part.ToArray(), survivors);
        }
    }
}

public sealed record Probe(string Change, string?[] Input, decimal WorstCase);

public sealed record Stage(string Event, decimal PossiblePrograms, int[] Choices,
                           string[][] Groups, Example? Evidence)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Decision[][] Table { get; init; } = [];
    public int Settled => Table.Sum(row => row.Count(c => c.Settled));
    public int Cells => Table.Sum(row => row.Length);
}

public sealed record Result(string Status, Stage[] Stages, Rule[] Baseline,
                            Rule[] Rules, Probe? Unanswered)
{
    public bool Ready => Status == "Ready";
}

public static class Development
{
    public static Result Grow(Seed seed, Func<Probe, Example?> ask)
    {
        seed.Validate();
        var roles = Enumerable.Range(0, seed.Outputs.Length).ToArray();
        var all = Grammar.Enumerate(seed.Inputs.Length).ToArray();
        Group[] groups = [new Group(roles, all)];
        var stages = new List<Stage>();

        foreach (var row in seed.Examples)
            groups = groups.SelectMany(g => g.Learn(row)).ToArray();

        Rule[] FirstChoices() =>
            roles.Select(i => groups.Single(g => g.Roles.Contains(i)).Candidates.First()).ToArray();

        void Record(string name, Example? evidence)
        {
            var counts = roles.Select(i => groups.Single(g => g.Roles.Contains(i)).Candidates.Length).ToArray();
            var names = groups.Select(g => g.Roles.Select(i => seed.Outputs[i]).ToArray()).ToArray();
            stages.Add(new Stage(name, Product(counts), counts, names, evidence)
            {
                Table = Maturation.Table(seed.Inputs.Length, roles.Length, groups)
            });
        }

        Record("Ordinary examples", null);
        if (stages[0].PossiblePrograms == 0)
            return new Result("No fit", stages.ToArray(), [], [], null);

        // Save a deliberately naive alternative for the comparison experiment.
        var baseline = FirstChoices();
        while (stages[^1].PossiblePrograms > 1)
        {
            var next = BestQuestion(seed, groups, stages[^1].PossiblePrograms);
            if (next is null)
                return new Result("Ambiguous", stages.ToArray(), baseline, [], null);

            var row = ask(next);
            if (row is null)
                return new Result("Needs answer", stages.ToArray(), baseline, [], next);

            seed.Check(row);
            if (!row.Input.SequenceEqual(next.Input))
                throw new InvalidDataException("The reply answers a different question.");

            groups = groups.SelectMany(g => g.Learn(row)).ToArray();
            Record(next.Change, row);
            if (stages[^1].PossiblePrograms == 0)
                return new Result("Contradiction or unsupported behavior", stages.ToArray(), baseline, [], null);
        }

        return new Result("Ready", stages.ToArray(), baseline, FirstChoices(), null);
    }

    // Pick the question with the smallest worst-case number of programs left.
    // We count every role independently, even while their candidate arrays are shared.
    private static Probe? BestQuestion(Seed seed, Group[] groups, decimal current)
    {
        Probe? winner = null;
        foreach (var probe in Questions(seed))
        {
            var worst = groups.SelectMany(group =>
            {
                int largest = group.Candidates.GroupBy(rule => rule.Predict(probe.input))
                                               .Max(bucket => bucket.Count());
                return Enumerable.Repeat(largest, group.Roles.Length);
            });
            decimal count = Product(worst);
            if (count < (winner?.WorstCase ?? current))
                winner = new Probe(probe.change, probe.input, count);
        }
        return winner;
    }

    // Ties favor withdrawals, then original column order. Questions are generated
    // before asking the owner. The planner cannot see the owner's answer bank.
    private static IEnumerable<(string change, string?[] input)> Questions(Seed seed)
    {
        for (int i = 0; i < seed.Inputs.Length; i++)
        {
            var altered = seed.Examples[0].Input.ToArray();
            altered[i] = null;
            yield return ($"Remove {seed.Inputs[i]}", altered);
        }
        for (int i = 0; i < seed.Inputs.Length; i++)
        {
            var altered = seed.Examples[0].Input.ToArray();
            altered[i] = "Delta Quartz";
            yield return ($"Change {seed.Inputs[i]}", altered);
        }
    }

    // With at most six inputs and outputs the largest product fits in decimal.
    private static decimal Product(IEnumerable<int> counts) =>
        counts.Aggregate(1m, (total, n) => total * n);
}
