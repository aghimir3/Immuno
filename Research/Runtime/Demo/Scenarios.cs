using Platform;

namespace Demo;

// These are inputs to the platform. There are no expected decisions here.
internal static class Scenarios
{
    public static void Selection()
    {
        var immuno = SampleWorkspace.Create();

        var preview = immuno.Select("Mira", "Preview", 42);
        Show("Mira chooses one document", preview, preview.Run());

        var wrong = immuno.Select("Mira", "Preview", 42);
        wrong.Deliver(99); // She may open 99, but never selected it for this job.
        Show("A queue substitutes 99", wrong, wrong.Run());

        var neighbor = immuno.Select("Leo", "Preview", 99);
        Show("Leo's independent job continues", neighbor, neighbor.Run());

        var comparison = immuno.Select("Mira", "Compare", 42, 99);
        Show("Mira explicitly selects both", comparison, comparison.Run());

        var count = immuno.Select("Mira", "WordCount", 42);
        Show("A third feature inherits the same checks", count, count.Run());
    }

    public static void Revocation()
    {
        var immuno = SampleWorkspace.Create();
        var job = immuno.Select("Mira", "Preview", 42);
        var first = job.Dispatch()!;
        job.Execute(first); // Result exists but remains private.

        immuno.Store.Revoke("Mira", 42);
        Show("Access ends before release", job, job.Publish(first));

        immuno.Store.Grant("Mira", 42);
        var fresh = immuno.Select("Mira", "Preview", 42);
        Show("A fresh selection after re-grant", fresh, fresh.Run());
    }

    public static void Timeout()
    {
        var immuno = SampleWorkspace.Create();
        var job = immuno.Select("Mira", "Preview", 42);
        var first = job.Dispatch()!;
        job.Execute(first);

        // Simulate a lost acknowledgement. The host retires the first attempt.
        var next = job.OnTimeout(first)!;
        job.Publish(first); // Late delivery. It must not consume the new attempt.
        job.Execute(next);
        Show("Only the replacement may publish", job, job.Publish(next));
    }

    public static void Show(string story, Job job, string? output)
    {
        Console.WriteLine($"\n{story}");
        foreach (var item in job.History)
            Console.WriteLine($"  {item.Source + ".cs",-19} {item.Decision,-12} {item.Reason}");

        Console.WriteLine($"  => {job.State} | {output ?? "(no output)"}");
    }
}
