namespace Observed.Platform;

// Keep the choice, not a copy of the contents. The grant identifies one
// uninterrupted period of access. Re-granting access creates a new grant.
internal sealed record Selection(int Id, int Revision, long Grant);

public sealed class DocumentStore
{
    private sealed record Document(int Revision, string Text);

    private readonly Dictionary<int, Document> documents = new();
    private readonly Dictionary<(string User, int Id), long> grants = new();
    private long nextGrant;

    // This small, single-process example orders access changes and release
    // decisions with one lock. Feature code never runs under the lock.
    internal object Gate { get; } = new();

    public void Save(int id, string text)
    {
        lock (Gate)
        {
            int revision = documents.TryGetValue(id, out var old) ? old.Revision + 1 : 1;
            documents[id] = new Document(revision, text);
        }
    }

    public void Grant(string user, int id)
    {
        lock (Gate)
        {
            if (!documents.ContainsKey(id)) throw new ArgumentException("Unknown document.");
            if (!grants.ContainsKey((user, id))) grants.Add((user, id), ++nextGrant);
        }
    }

    public void Revoke(string user, int id)
    {
        lock (Gate) grants.Remove((user, id));
    }

    // Internal operations below are called while holding Gate.
    internal Selection? Pin(string user, int id) =>
        grants.TryGetValue((user, id), out long grant)
            ? new Selection(id, documents[id].Revision, grant)
            : null;

    internal string? Changed(string user, Selection[] inputs)
    {
        foreach (var input in inputs)
        {
            if (!grants.TryGetValue((user, input.Id), out long grant) || grant != input.Grant)
                return "The original access grant is no longer active.";
            if (documents[input.Id].Revision != input.Revision)
                return "The selected document has a different revision.";
        }
        return null;
    }

    // Only trusted, pinned inputs can reach this method.
    internal string[] Read(Selection[] inputs) =>
        Array.ConvertAll(inputs, input => documents[input.Id].Text);
}
