using System.Collections.Concurrent;
using System.Threading;
using DataFile = System.IO.File;

// A small pre-existing app. The worker, callers and references know nothing about Immuno.
var desk = new TicketDesk();

void Show(string scenario, Func<string> work)
{
    try { Console.WriteLine($"{scenario} | {work()}"); }
    catch (OperationCanceledException) { Console.WriteLine($"{scenario} | cancelled"); }
    catch (Exception ex) { Console.WriteLine($"{scenario} | {ex.Message.Split(':')[0]}"); }
}

Show("Original selection", () => desk.Open(42));
desk.NextDelivery = 99;
Show("Changed delivery", () => desk.Open(42));
Show("Catch and continue", () => desk.TryFallback(42));
desk.NextDelivery = null;
Show("Other job", () => desk.Open(99));
Show("Change during rendering", () => desk.ReplaceDuringWork(42));
Show("Fresh request", () => desk.Open(42));
using var stop = new CancellationTokenSource();
desk.Cancel = stop.Cancel;
Show("Cancel before release", () => desk.Render(99, stop.Token));
Show("Unselected file", () => Labels.FileTitle("fixture.txt"));
Show("Change input array", () => Labels.Redact(["Original"])[0]);
Func<string, string> byDelegate = Labels.Normalize;
Show("Normal delegate", () => byDelegate("  ready  "));

public class TicketDesk
{
    private readonly ConcurrentDictionary<int, string> titles =
        new(new Dictionary<int, string> { [42] = "Mira", [99] = "Leo" });

    public int? NextDelivery { get; set; }
    public Action? Cancel { get; set; }

    public string Open(int id)
    {
        id = NextDelivery ?? id;
        return titles[id];
    }

    public string TryFallback(int id)
    {
        try { return titles.TryGetValue(NextDelivery ?? id, out var title) ? title : "empty"; }
        catch { return "fallback"; }
    }

    public string ReplaceDuringWork(int id)
    {
        string first = titles[id];
        titles[id] = "Updated";
        return first;
    }

    public string Render(int id, CancellationToken cancellation = default)
    {
        string title = titles[id];
        Cancel?.Invoke();
        return title;
    }
}

public static class Labels
{
    public static string FileTitle(string label) =>
        DataFile.ReadAllText(Path.Combine(AppContext.BaseDirectory, label)).Trim();

    public static string[] Redact(string[] labels)
    {
        labels[0] = "Changed";
        return labels;
    }

    public static string Normalize(string text) => text.Trim().ToUpperInvariant();
}
