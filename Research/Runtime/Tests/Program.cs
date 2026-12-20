using Features;
using Platform;
using Tests;

// Run with "dotnet run --project Tests". No external test framework.
int passed = 0, failed = 0;

void Check(string name, Action test)
{
    try
    {
        test();
        passed++;
        Console.WriteLine($"PASS  {name}");
    }
    catch (Exception error)
    {
        failed++;
        Console.WriteLine($"FAIL  {name} | {error.Message}");
    }
}

static void Require(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static Immuno Sample(Type? features = null, bool explain = true)
{
    var immuno = new Immuno(features ?? typeof(Documents), explain);
    immuno.Store.Save(42, "First title\nPrivate paragraph");
    immuno.Store.Save(99, "Shared file");
    immuno.Store.Grant("Mira", 42);
    immuno.Store.Grant("Mira", 99);
    immuno.Store.Grant("Leo", 99);
    return immuno;
}

Check("Discovers a new feature without registration", () =>
{
    var immuno = Sample(typeof(Probe));
    Require(immuno.Select("Mira", "Upper", 99).Run() == "SHARED FILE", "Missing feature");
});

Check("Selection is copied and input order is preserved", () =>
{
    int[] chosen = [42, 99];
    var job = Sample().Select("Mira", "Compare", chosen);
    Array.Reverse(chosen);
    Require(job.Run() == "First title / Shared file", "Mutable selection");
});

Check("Unknown actions, missing inputs, duplicates and extra inputs fail closed", () =>
{
    var immuno = Sample();
    Job[] rejected = [
        immuno.Select("Mira", "Unknown", 42), immuno.Select("Mira", "Compare", 42),
        immuno.Select("Mira", "Compare", 42, 42), immuno.Select("Mira", "Preview", 42, 99),
        immuno.Select("Mira", "Preview"), immuno.Select("Mira", "Preview", 500)];
    Require(rejected.All(j => j.State == JobState.Stopped && j.Run() is null), "Unexpected start");
});

Check("An account cannot select someone else's document", () =>
{
    var job = Sample().Select("Leo", "Preview", 42);
    Require(job.State == JobState.Stopped && job.Run() is null, "Grant ignored");
});

Check("A substituted ID stops this job before any feature call", () =>
{
    var immuno = Sample(typeof(Probe));
    Probe.Calls = 0;
    var job = immuno.Select("Mira", "CountCalls", 42);
    Require(job.Deliver(99) is null && job.Run() is null, "Substitution accepted");
    Require(job.State == JobState.Stopped && Probe.Calls == 0, "Feature ran");
    Require(immuno.Select("Leo", "CountCalls", 99).Run() == "OK", "Neighbor affected");
});

Check("Reordered queue inputs cannot swap left and right", () =>
{
    var job = Sample().Select("Mira", "Compare", 42, 99);
    Require(job.Deliver(99, 42) is null && job.State == JobState.Stopped, "Order changed");
});

Check("A valid queued request runs exactly once", () =>
{
    var job = Sample().Select("Mira", "WordCount", 42);
    var a = job.Deliver(42)!;
    Require(job.Deliver(42) is null && job.Publish(a) is null, "Duplicate or premature delivery");
    Require(job.Execute(a) && !job.Execute(a), "Execution count");
    Require(job.Publish(a) == "4" && job.Publish(a) is null, "Double release");
});

Check("Revocation before reading prevents a feature call", () =>
{
    var immuno = Sample(typeof(Probe));
    Probe.Calls = 0;
    var job = immuno.Select("Mira", "CountCalls", 42);
    var a = job.Dispatch()!;
    immuno.Store.Revoke("Mira", 42);
    Require(!job.Execute(a) && Probe.Calls == 0, "Revoked read");
});

Check("Revoking either document withholds a staged comparison", () =>
{
    var immuno = Sample();
    var job = immuno.Select("Mira", "Compare", 42, 99);
    var a = job.Dispatch()!;
    Require(job.Execute(a), "No staged result");
    immuno.Store.Revoke("Mira", 99);
    Require(job.Publish(a) is null && job.State == JobState.Stopped, "Revoked release");
});

Check("Granting access again never reopens an old job", () =>
{
    var immuno = Sample();
    var old = immuno.Select("Mira", "Preview", 42);
    immuno.Store.Revoke("Mira", 42);
    immuno.Store.Grant("Mira", 42);
    Require(old.Run() is null, "Old grant revived");
    Require(immuno.Select("Mira", "Preview", 42).Run() == "First title", "New grant failed");
});

Check("A new revision cannot replace the one selected", () =>
{
    var immuno = Sample();
    var job = immuno.Select("Mira", "Preview", 42);
    immuno.Store.Save(42, "Revised");
    Require(job.Run() is null, "Read a different revision");
});

Check("Attempt numbers are not credentials", () =>
{
    var immuno = Sample();
    var one = immuno.Select("Mira", "Preview", 42);
    var two = immuno.Select("Leo", "Preview", 99);
    var a = one.Dispatch()!;
    var b = two.Dispatch()!;
    Require(!two.Execute(a) && two.Execute(b), "Foreign token executed");
    Require(two.Publish(a) is null && two.Publish(b) == "Shared file", "Foreign token released");
});

Check("An expired attempt cannot overwrite a fresh result", () =>
{
    var job = Sample(typeof(Probe)).Select("Mira", "SlowFirst", 42);
    var a = job.Dispatch()!;
    var running = Task.Run(() => job.Execute(a));
    try
    {
        Require(Probe.Entered.Wait(5000), "Worker did not start");
        var b = job.OnTimeout(a)!;
        Require(job.Execute(b), "Replacement failed");
        Probe.Resume.Set();
        Require(!running.GetAwaiter().GetResult(), "Late result was staged");
        Require(job.Publish(a) is null && job.Publish(b) == "fresh", "Wrong winner");
    }
    finally { Probe.Resume.Set(); }
});

Check("Timeout cannot revive a revoked grant", () =>
{
    var immuno = Sample();
    var job = immuno.Select("Mira", "Preview", 42);
    var a = job.Dispatch()!;
    immuno.Store.Revoke("Mira", 42);
    Require(job.OnTimeout(a) is null && job.State == JobState.Stopped, "Reissued");
});

Check("A second timeout stops the job", () =>
{
    var job = Sample().Select("Mira", "Preview", 42);
    var b = job.OnTimeout(job.Dispatch()!)!;
    Require(job.OnTimeout(b) is null && job.State == JobState.Stopped, "Unbounded retry");
});

Check("64 competing publishers get one result", () =>
{
    var job = Sample().Select("Mira", "Preview", 42);
    var a = job.Dispatch()!;
    Require(job.Execute(a), "No result");
    string?[] outputs = new string?[64];
    Parallel.For(0, outputs.Length, i => outputs[i] = job.Publish(a));
    Require(outputs.Count(value => value != null) == 1, "Release count");
    Require(job.State == JobState.Released, "Missing final state");
});

Check("Feature failures stay local and diagnostics omit document contents", () =>
{
    var immuno = Sample(typeof(Probe));
    var job = immuno.Select("Mira", "Fail", 42);
    Require(job.Run() is null && job.State == JobState.Stopped, "Failure not contained");
    Require(job.History.All(x => !x.Reason.Contains("Private paragraph")), "Text leaked");
    Require(immuno.Select("Leo", "Upper", 99).Run() == "SHARED FILE", "Neighbor failed");
});

Check("Enforcement still works with explanations off", () =>
{
    var job = Sample(explain: false).Select("Mira", "Preview", 42);
    Require(job.Deliver(99) is null && job.State == JobState.Stopped, "Check disabled");
    Require(job.History.Length == 0, "Tracing enabled");
});

Check("An unsupported method stops discovery", () =>
{
    try { _ = new Immuno(typeof(Unsupported)); }
    catch (ArgumentException) { return; }
    throw new Exception("Unsupported signature accepted");
});

Console.WriteLine($"\n{passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
