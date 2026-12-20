namespace Seedling;

public sealed record Difference(string Output, string[] RequireAnyOf, int[] ChangedMasks,
                                Influence[] NewInfluences);
public sealed record Revision(Rule[] Rules, Difference[] Differences)
{
    public static int Mask(string?[] values) =>
        Enumerable.Range(0, values.Length).Sum(i => values[i] is null ? 0 : 1 << i);

    // A new generation can add one kind of guard per output. It may only
    // suppress an existing value. Suppression itself can still reveal a fact.
    // Search the subsets of input fields. Demand exact change scope, even
    // for availability patterns which have never appeared in a teaching row.
    public static Revision Propose(Seed seed, Result original, Example[] request)
    {
        if (!original.Ready || request.Length == 0)
            throw new InvalidDataException("Supply a complete app and a nonempty change request.");
        foreach (var row in request) seed.Check(row);

        int masks = 1 << seed.Inputs.Length;
        var required = seed.Examples.Concat(original.Stages.Skip(1).Select(s => s.Evidence!))
                                    .Concat(request).ToArray();
        var rules = original.Rules.ToArray();
        var changes = new List<Difference>();
        for (int role = 0; role < rules.Length; role++)
        {
            var before = rules[role];
            var allowed = request.Where(r => before.Predict(r.Input) != r.Output[role])
                                 .Select(r => Mask(r.Input)).Distinct().Order().ToArray();
            if (allowed.Length == 0) continue;

            bool Works(Rule candidate)
            {
                if (required.Any(r => candidate.Predict(r.Input) != r.Output[role])) return false;
                var affected = Enumerable.Range(0, masks).Where(mask =>
                    Maturation.Simplify(candidate, mask) != Maturation.Simplify(before, mask));
                return affected.SequenceEqual(allowed);
            }

            // Prefer the fewest dependencies. Equal sizes break by numerical mask.
            var guard = Enumerable.Range(1, masks - 1)
                .Select(set => before with { RequireAny = set })
                .OrderBy(rule => rule.RequiredFields().Count()).FirstOrDefault(Works);
            if (guard is null)
                throw new InvalidDataException($"No exact withholding revision fits {seed.Outputs[role]}. No export.");
            rules[role] = guard;
            var fields = guard.RequiredFields().Select(i => seed.Inputs[i]).ToArray();
            var influences = Influence.Find(seed, before, guard).ToArray();
            changes.Add(new Difference(seed.Outputs[role], fields, allowed, influences));
        }
        if (changes.Count == 0) throw new InvalidDataException("The requested behavior already holds.");
        return new Revision(rules, changes.ToArray());
    }
}
