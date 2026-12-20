using Observed.Platform;

namespace Observed;

// The private parent process owns the entire session. This is not a public endpoint.
// Do not forward client JSON. User, action, job and attempt must come from the host.
public sealed record Command(string Op, string? User = null, string? Action = null,
    int? Id = null, int[]? Ids = null, string? Text = null, long? Job = null, long? Attempt = null);

public sealed record Reply(bool Ok, string State, long? Job = null, long? Attempt = null,
    string? Action = null, string[]? Inputs = null, string? Output = null);

internal sealed class Broker(Immuno immuno, HashSet<string> external)
{
    private sealed class Pending(Job job, string action)
    {
        internal Job Job { get; } = job;
        internal string Action { get; } = action;
        internal Attempt? Current { get; set; }
        internal long Ticket { get; set; }
    }

    private readonly Dictionary<long, Pending> jobs = [];
    private long sequence;
    public static Reply Refuse() => new(false, "rejected");

    // The stdio host calls this serially, one request at a time.
    public Reply Handle(Command command)
    {
        var user = command.User;
        switch (command.Op)
        {
            case "save" when command.Id is int id && command.Text is string text:
                immuno.Store.Save(id, text);
                return new(true, "saved");
            case "grant" when command.Id is int grant && !string.IsNullOrWhiteSpace(user):
                immuno.Store.Grant(user, grant);
                return new(true, "granted");
            case "revoke" when command.Id is int revoke && !string.IsNullOrWhiteSpace(user):
                immuno.Store.Revoke(user, revoke);
                return new(true, "revoked");
            case "select" when command.Action is string name && command.Ids is int[] chosen &&
                !string.IsNullOrWhiteSpace(user) && jobs.Count < 4096:
                var selected = immuno.Select(user, name, chosen);
                if (selected.State != JobState.Ready) return Refuse();
                long key = checked(++sequence);
                jobs.Add(key, new Pending(selected, name));
                return new(true, "ready", key);
        }

        if (command.Job is not long index || !jobs.TryGetValue(index, out var entry)) return Refuse();
        var job = entry.Job;
        Reply Stop()
        {
            jobs.Remove(index);
            return new(false, "stopped", index);
        }
        Reply Start(Attempt? attempt)
        {
            if (attempt is null) return Stop();
            entry.Current = attempt;
            entry.Ticket = checked(++sequence);
            if (external.Contains(entry.Action))
            {
                var inputs = job.TakeExternal(attempt);
                return inputs is null ? Stop() : new(true, "work", index, entry.Ticket, entry.Action, inputs);
            }
            return job.Execute(attempt) ? new(true, "staged", index, entry.Ticket) : Stop();
        }

        if (command.Op == "cancel") return Stop();
        if (command.Op == "begin" && entry.Current is null && command.Ids is int[] delivered)
            return Start(job.Deliver(delivered));
        if (entry.Current is not Attempt current || command.Attempt != entry.Ticket) return Refuse();
        switch (command.Op)
        {
            case "retry": return Start(job.OnTimeout(current));
            case "submit" when command.Text is string result && external.Contains(entry.Action)
                             && job.State == JobState.Running:
                return job.SubmitExternal(current, result)
                    ? new(true, "staged", index, entry.Ticket) : Stop();
            case "publish" when job.State == JobState.Staged:
                var output = job.Publish(current);
                jobs.Remove(index);
                return output is null ? new(false, "stopped", index) :
                    new(true, "released", index, entry.Ticket, Output: output);
            default: return Refuse();
        }
    }
}
