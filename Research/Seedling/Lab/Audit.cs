namespace Seedling;

// Independent challenges may veto a proposed app. They never choose a rule.
// A failed check is information for the owner, never an automatic exception.
public sealed record Mismatch(int Row, string Output, string? Expected, string? Actual);

public static class Audit
{
    public static IEnumerable<Mismatch> Check(Seed seed, Rule[] rules, Example[] challenges)
    {
        if (rules.Length != seed.Outputs.Length || challenges.Length == 0)
            throw new InvalidDataException("The audit requires a complete program and at least one case.");
        for (int i = 0; i < challenges.Length; i++)
        {
            var row = challenges[i];
            seed.Check(row);
            for (int role = 0; role < rules.Length; role++)
            {
                string? actual = rules[role].Predict(row.Input);
                if (actual != row.Output[role])
                    yield return new Mismatch(i + 1, seed.Outputs[role], row.Output[role], actual);
            }
        }
    }
}
