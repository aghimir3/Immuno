namespace Observed.Platform;

// One user's selection, one action, at most one released result.
// The caller is the trusted host. Features never receive this object.
public sealed class Job
{
    private readonly DocumentStore store;
    private readonly Plan? plan;
    private readonly List<Observation>? history;
    private JobState state;
    private Attempt? active;
    private string? staged;

    internal Job(DocumentStore store, Plan? plan, List<Observation>? history)
    {
        this.store = store;
        this.plan = plan;
        this.history = history;
        state = plan is null ? JobState.Stopped : JobState.Ready;
    }

    public JobState State { get { lock (store.Gate) return state; } }
    public Observation[] History { get { lock (store.Gate) return history?.ToArray() ?? []; } }

    // The ordinary path needs no queue, special feature hooks or model call.
    public string? Run()
    {
        var attempt = Dispatch();
        return attempt is not null && Execute(attempt) ? Publish(attempt) : null;
    }

    public Attempt? Dispatch() => Begin(null);

    // Optional simulated queue. A message can name inputs but never grant them.
    public Attempt? Deliver(params int[] ids) => Begin(ids.ToArray());

    private Attempt? Begin(int[]? received)
    {
        lock (store.Gate)
        {
            if (state != JobState.Ready || plan is null) return null;

            // Require exact identity AND order. Read later from the trusted plan,
            // never from the message, even after a successful comparison.
            if (received is not null && !received.SequenceEqual(plan.Inputs.Select(i => i.Id)))
            {
                history?.Add(new("Job", "Delivery", $"Queue supplied [{string.Join(", ", received.Take(3))}]."));
                Stop("The delivered inputs differ from the selection. Nothing was read.");
                return null;
            }

            return Issue(1);
        }
    }

    // The trusted supervisor calls this on a missing response. Allow one replacement.
    public Attempt? OnTimeout(Attempt lost)
    {
        lock (store.Gate)
        {
            if (!IsCurrent(lost)) return null;
            if (lost.Number >= 2)
            {
                Stop("Retry budget exhausted.");
                return null;
            }

            history?.Add(new("Job", "Retired", "Attempt 1 timed out. Discard its output."));
            return Issue(2);
        }
    }

    private Attempt? Issue(int number)
    {
        if (!StillAllowed()) return null;
        staged = null;
        active = new Attempt(number);
        state = JobState.Dispatched;
        history?.Add(new("Job", "Dispatched", $"Attempt {number} uses the original selection."));
        return active;
    }

    public bool Execute(Attempt attempt)
    {
        if (plan?.Feature.Run is not { } run) return false;
        var text = Take(attempt);
        if (text is null) return false;

        // Slow work must not stop another job or prevent a revocation.
        try { return Stage(attempt, run(text)); }
        catch (Exception)
        {
            lock (store.Gate)
            {
                if (IsCurrent(attempt)) Stop("Feature failed. No result released.");
            }
            return false;
        }
    }

    // Only the trusted host may take the exact inputs for a registered external action.
    internal string[]? TakeExternal(Attempt attempt) =>
        plan?.Feature is { Run: null } ? Take(attempt) : null;

    internal bool SubmitExternal(Attempt attempt, string result) =>
        plan?.Feature is { Run: null } && Stage(attempt, result);

    private string[]? Take(Attempt attempt)
    {
        lock (store.Gate)
        {
            if (!IsCurrent(attempt) || state != JobState.Dispatched || !StillAllowed()) return null;
            var text = store.Read(plan!.Inputs);
            state = JobState.Running;
            history?.Add(new("Job", "Read", $"Passed {text.Length} input(s) to {plan.Feature.Name}."));
            return text;
        }
    }

    private bool Stage(Attempt attempt, string? result)
    {
        lock (store.Gate)
        {
            if (!IsCurrent(attempt) || state != JobState.Running || !StillAllowed()) return false;
            if (result is null)
            {
                Stop("Feature returned no result.");
                return false;
            }
            staged = result;
            state = JobState.Staged;
            history?.Add(new("Job", "Staged", "Result is private until the final check."));
            return true;
        }
    }

    public string? Publish(Attempt attempt)
    {
        // Revoke, Save, OnTimeout and Publish all use the same lock. A pending
        // result cannot slip through between this check and the state change.
        lock (store.Gate)
        {
            if (!IsCurrent(attempt) || state != JobState.Staged || !StillAllowed()) return null;
            var output = staged;
            state = JobState.Released;
            active = null;
            staged = null;
            history?.Add(new("Job", "Released", $"Attempt {attempt.Number} won the only release."));
            return output;
        }
    }

    private bool IsCurrent(Attempt attempt)
    {
        if (active is not null && ReferenceEquals(attempt, active)) return true;
        if (history is { Count: < 24 })
            history.Add(new("Job", "Ignored", "Stale, foreign or already used attempt."));
        return false;
    }

    private bool StillAllowed()
    {
        var reason = store.Changed(plan!.User, plan.Inputs);
        if (reason is null) return true;
        Stop(reason);
        return false;
    }

    private void Stop(string reason)
    {
        state = JobState.Stopped;
        staged = null;
        active = null;
        history?.Add(new("Job", "Stopped", reason));
    }
}
