using System;
using System.Collections.Generic;

// Test fixture for the trusted picker. Both users can normally open
// the shared schedule, but Mira did not select it for job A.
var report = new Document(42, "Mira's report\nNotes");
var schedule = new Document(99, "Shared schedule\nNotes");
var a = new Job("A", report);
var b = new Job("B", schedule);

a.Run(Features.Preview, 42);
a.Run(Features.Preview, 99); // Simulate a stale reference after admission.
a.Run(Features.Preview, 42); // A stopped job stays stopped.
b.Run(Features.Preview, 99);

// A fresh user action explicitly selects two items.
var c = new Job("C", report, schedule);
c.Run(Features.Compare, 42, 99);

record Document(int Id, string Text);

// Shared platform code. The picker supplies authorized objects.
// IDs from a worker or queue can never expand this selection.
sealed class Job
{
    private readonly string name;
    private readonly Dictionary<int, string> selected = new();
    private bool stopped;

    public Job(string name, params Document[] picked)
    {
        this.name = name;
        foreach (var item in picked) selected.Add(item.Id, item.Text);
    }

    public void Run(Func<string, string> feature, int id) =>
        Bind(values => feature(values[0]), id);

    public void Run(Func<string, string, string> feature, int first, int second) =>
        Bind(values => feature(values[0], values[1]), first, second);

    private void Bind(Func<string[], string> feature, params int[] requested)
    {
        if (stopped)
        {
            Console.WriteLine(name + " | Already stopped");
            return;
        }

        var values = new string[requested.Length];
        for (int i = 0; i < requested.Length; i++)
        {
            if (!selected.TryGetValue(requested[i], out var value))
            {
                stopped = true;
                Console.WriteLine(name + " | Outside selection. Job stopped.");
                return;
            }
            values[i] = value;
        }

        Console.WriteLine(name + " | " + feature(values));
    }
}
