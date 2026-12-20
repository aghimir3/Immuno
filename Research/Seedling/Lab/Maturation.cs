namespace Seedling;

// Missing data can simplify a join to one part, or to no value.
// Compare the resulting expressions, including their source columns.
// Never decide by comparing the strings they happen to produce today.
public readonly record struct Decision(bool Settled, Rule? Expression)
{
    public string Status => !Settled ? "pending" : Expression is null ? "withheld" : "value";
}

public static class Maturation
{
    public static Rule? Simplify(Rule rule, int mask)
    {
        if (rule.RequireAny != 0)
        {
            if ((rule.RequireAny & mask) == 0) return null;
            rule = rule with { RequireAny = 0 };
        }
        bool Present(Atom a) => (mask & (1 << a.Field)) != 0;
        bool left = Present(rule.Left);
        if (rule.Right is null) return left ? rule : null;
        bool right = Present(rule.Right);
        if (left && right) return new Rule(rule.Left, rule.Right, rule.Separator);
        if (left && rule.KeepLeft) return new Rule(rule.Left);
        if (right && rule.KeepRight) return new Rule(rule.Right);
        return null;
    }

    public static Decision Agree(Rule[] candidates, int mask)
    {
        if (candidates.Length == 0) return new Decision(false, null);
        var first = Simplify(candidates[0], mask);
        for (int i = 1; i < candidates.Length; i++)
            if (Simplify(candidates[i], mask) != first) return new Decision(false, null);
        return new Decision(true, first);
    }

    // This table is computed while developing the app. A compiled preview
    // uses a switch with at most 64 cases and never carries the candidate sets.
    public static Decision[][] Table(int inputCount, int outputCount, Group[] groups)
    {
        var table = new Decision[1 << inputCount][];
        for (int mask = 0; mask < table.Length; mask++)
        {
            table[mask] = new Decision[outputCount];
            foreach (var group in groups)
            {
                var decision = Agree(group.Candidates, mask);
                foreach (int role in group.Roles) table[mask][role] = decision;
            }
        }
        return table;
    }
}
