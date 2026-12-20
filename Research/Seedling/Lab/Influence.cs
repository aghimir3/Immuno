namespace Seedling;

// Does an output start revealing the PRESENCE of a previously unrelated field?
// The example contains only availability bits. No private strings are required.
public sealed record Influence(string Input, int Without, int With,
                               string WithoutResult, string WithResult)
{
    public static IEnumerable<Influence> Find(Seed seed, Rule before, Rule after)
    {
        for (int i = 0; i < seed.Inputs.Length; i++)
        {
            if (before.Left.Field == i || before.Right?.Field == i ||
                before.RequiredFields().Contains(i)) continue;

            int bit = 1 << i;
            for (int mask = 0; mask < 1 << seed.Inputs.Length; mask++)
            {
                if ((mask & bit) != 0) continue;
                var without = Maturation.Simplify(after, mask);
                var with = Maturation.Simplify(after, mask | bit);
                if ((without is null) == (with is null)) continue;
                yield return new Influence(seed.Inputs[i], mask, mask | bit,
                    without is null ? "withheld" : "value",
                    with is null ? "withheld" : "value");
                break; // One witness is sufficient for this output and field.
            }
        }
    }
}
