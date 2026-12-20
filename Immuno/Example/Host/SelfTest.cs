using Observed.Platform;

namespace Observed;

internal static class SelfTest
{
    private static int calls;
    public static string FirstLine(string text)
    {
        calls++;
        return text.Split('\n')[0];
    }
    public static string Compare(string a, string b) => a + b;
    public static string Broken(string text) => throw new InvalidOperationException(text);

    internal static int Run()
    {
        var immuno = new Immuno(typeof(SelfTest), true);
        var s = immuno.Store;
        s.Save(42, "Report\nDraft");
        s.Save(99, "Calendar");
        s.Grant("Mira", 42);
        s.Grant("Mira", 99);
        s.Grant("Leo", 99);
        int count = 0;
        void Check(bool pass, string story)
        {
            if (!pass) throw new InvalidOperationException(story);
            Console.WriteLine("PASS  " + story);
            count++;
        }
        Job Pick() => immuno.Select("Mira", "FirstLine", 42);
        var a = Pick();
        Check(a.Deliver(99) is null && calls == 0 && a.State == JobState.Stopped, "Substitution blocked before reading");
        Check(immuno.Select("Leo", "FirstLine", 99).Run() == "Calendar", "Independent job released");
        Check(immuno.Select("Leo", "FirstLine", 42).Run() is null, "Missing grant rejected");
        Check(immuno.Select("Mira", "Unknown", 42).Run() is null, "Unknown feature rejected");
        Check(immuno.Select("Mira", "Compare", 42, 99).Deliver(99, 42) is null, "Reordering stopped");
        Check(immuno.Select("Mira", "Compare", 42, 42).Run() is null, "Duplicate inputs rejected");
        var b = Pick();
        var x = b.Dispatch()!;
        Check(b.Execute(x), "Output staged");
        s.Revoke("Mira", 42);
        s.Grant("Mira", 42);
        Check(b.Publish(x) is null, "Re-grant cannot revive an old job");
        var c = Pick();
        s.Save(42, "Updated");
        Check(c.Run() is null, "Revision change stopped before reading");
        var d = Pick();
        var old = d.Dispatch()!;
        d.Execute(old);
        var next = d.OnTimeout(old)!;
        Check(d.Publish(old) is null && d.Execute(next) && d.Publish(next) == "Updated" &&
            d.Publish(next) is null, "Only the replacement released, exactly once");
        var e = Pick();
        var first = e.Dispatch()!;
        Check(e.OnTimeout(e.OnTimeout(first)!) is null, "Retry budget applied");
        var bad = immuno.Select("Mira", "Broken", 42);
        Check(bad.Run() is null && bad.State == JobState.Stopped, "Feature failure contained");
        Console.WriteLine($"{count} runtime checks passed. These tests use synthetic methods.");
        return 0;
    }
}
