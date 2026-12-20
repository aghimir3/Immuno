using Seedling;

public static class Replay
{
    // Data for the offline HTML controls. The first and third stages use
    // the interpreter. The full, revised and one-answer apps are compiled.
    public static object Capture(Result result, Revision revision, Example[] cases)
    {
        var frames = new List<object>();
        for (int step = 0; step < 5; step++)
        foreach (var row in cases.OrderBy(row => Revision.Mask(row.Input)))
        {
            var input = row.Input;
            int mask = Revision.Mask(input);
            var cells = step < 4 ? result.Stages[step].Table[mask] :
                revision.Rules.Select(r => new Decision(true, Maturation.Simplify(r, mask))).ToArray();
            var preview = PartialView.Apply(input);
            var values = step switch
            {
                1 => preview.Select(c => c.Text).ToArray(),
                3 => Behavior.Apply(input),
                4 => Revised.Behavior.Apply(input),
                _ => cells.Select(c => c.Expression?.Predict(input)).ToArray()
            };
            for (int i = 0; i < cells.Length; i++)
                if (values[i] != cells[i].Expression?.Predict(input))
                    throw new Exception("Replay differs from normalized expression.");

            frames.Add(new { step, mask, input, values, states = cells.Select(c => c.Status).ToArray() });
        }
        return frames;
    }
}
