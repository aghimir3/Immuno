namespace Observed.Platform;

// Explanations belong to the trusted host. They never contain document text,
// feature exception messages, output, passwords or reusable access tokens.
public sealed record Observation(string Source, string Decision, string Reason);

public enum JobState { Ready, Dispatched, Running, Staged, Released, Stopped }

// Identity, not its display number, links an attempt to a job.
// There is deliberately no public setter, constructor or result field.
public sealed class Attempt
{
    internal Attempt(int number) => Number = number;
    public int Number { get; }
}
