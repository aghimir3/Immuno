namespace Observed.Platform;

// Only the trusted application host gets an Immuno instance. The feature library gets text.
public sealed class Immuno
{
    private readonly FeatureCatalog catalog;
    private readonly bool explain;

    public DocumentStore Store { get; } = new();
    public IEnumerable<string> Actions => catalog.Names;

    public Immuno(Type approvedFeatures, bool explain = false)
    {
        catalog = new FeatureCatalog(approvedFeatures);
        this.explain = explain;
    }

    internal Immuno(IEnumerable<Feature> approved, bool explain)
    {
        catalog = new FeatureCatalog(approved);
        this.explain = explain;
    }

    // TRUST BOUNDARY. The host supplies an authenticated user and a confirmed
    // selection. Never fill these from an unverified client or queued message.
    public Job Select(string user, string action, params int[] picked)
    {
        var history = explain ? new List<Observation>() : null;
        var ids = picked.ToArray(); // The caller cannot edit this job's choice later.
        history?.Add(new("Immuno", "Selection", $"{user} chose {action} with [{string.Join(", ", ids)}]."));

        Job Reject(string reason)
        {
            history?.Add(new("Immuno", "Stopped", reason));
            return new Job(Store, null, history);
        }

        var feature = catalog.Find(action);
        if (feature is null) return Reject("No approved feature has that name.");

        history?.Add(new("FeatureCatalog", "Shape", $"{feature.Name} takes {feature.Inputs} text input(s)."));
        if (ids.Length != feature.Inputs || ids.Distinct().Count() != ids.Length)
            return Reject("Choose exactly one different document per input.");

        lock (Store.Gate)
        {
            var inputs = new Selection[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                var pin = Store.Pin(user, ids[i]);
                if (pin is null) return Reject("At least one selection is unavailable to this user.");

                inputs[i] = pin;
                history?.Add(new("DocumentStore", "Pinned", $"Document {pin.Id}, revision {pin.Revision}."));
            }

            return new Job(Store, new Plan(user, feature, inputs), history);
        }
    }
}

// This private job plan stays in the platform. A queue cannot replace it.
internal sealed record Plan(string User, Feature Feature, Selection[] Inputs);
