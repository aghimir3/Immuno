using Seedling;

public static class Counterfactuals
{
    // Try every different owner intent the Event examples can express.
    // The teacher knows its own rules. The planner gets only the answers it requests.
    public static void Run(Seed seed)
    {
        var pool = Grammar.Enumerate(seed.Inputs.Length).ToArray();
        Rule[] Fits(int index) => pool.Where(rule =>
            seed.Examples.All(row => rule.Predict(row.Input) == row.Output[index])).ToArray();
        var badge = Fits(0);
        var roster = Fits(1);
        var sign = Fits(2);
        int count = 0, naive = 0, settledChecks = 0;
        var histogram = new SortedDictionary<int, int>();

        foreach (var a in badge)
        foreach (var b in roster)
        foreach (var c in sign)
        {
            Rule[] target = [a, b, c];
            var child = Development.Grow(seed, probe =>
                new Example(probe.Input, target.Select(rule => rule.Predict(probe.Input)).ToArray()));
            if (!child.Ready || !target.SequenceEqual(child.Rules))
                throw new Exception("Failed to recover the hidden intent.");

            count++;
            if (child.Baseline.SequenceEqual(target)) naive++;
            int answers = child.Stages.Length - 1;
            histogram[answers] = histogram.GetValueOrDefault(answers) + 1;

            // Every settled expression must survive to the final sibling chosen
            // by this teacher. This includes intentional blank decisions.
            foreach (var stage in child.Stages.SkipLast(1))
            for (int mask = 0; mask < stage.Table.Length; mask++)
            for (int role = 0; role < target.Length; role++)
            {
                var decision = stage.Table[mask][role];
                if (!decision.Settled) continue;
                if (decision != child.Stages[^1].Table[mask][role])
                    throw new Exception("An earlier settled expression changed.");
                settledChecks++;
            }
        }
        if (count != 32 || naive != 1) throw new Exception("Unexpected space of intents.");
        Console.WriteLine($"Recovered {count}/{count} possible Event programs. First fit recovered {naive}/{count}.");
        Console.WriteLine(string.Join(", ", histogram.Select(x => $"{x.Value} programs took {x.Key} answers")));
        Console.WriteLine($"Earlier settled decisions compared with final expressions: {settledChecks}, changes: 0.");
    }
}
