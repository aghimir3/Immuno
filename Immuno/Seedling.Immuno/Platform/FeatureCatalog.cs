using System.Reflection;

namespace Observed.Platform;

// A signature tells us how much input a function needs. It grants no access.
internal sealed record Feature(string Name, int Inputs, Func<string[], string>? Run);

internal sealed class FeatureCatalog
{
    private readonly Dictionary<string, Feature> entries = new(StringComparer.Ordinal);

    public IEnumerable<string> Names => entries.Keys.Order(StringComparer.Ordinal);
    public Feature? Find(string name) => entries.GetValueOrDefault(name);

    internal FeatureCatalog(IEnumerable<Feature> approved)
    {
        foreach (var action in approved)
        {
            if (string.IsNullOrWhiteSpace(action.Name) || action.Inputs is < 1 or > 2 ||
                !entries.TryAdd(action.Name, action))
                throw new ArgumentException("Invalid or duplicate action.");
        }
    }

    // Only inspect the class explicitly supplied by the trusted host, once at startup.
    public FeatureCatalog(Type approved)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly;

        foreach (var method in approved.GetMethods(flags))
        {
            var args = method.GetParameters();
            if (method.IsGenericMethod || method.IsSpecialName || method.ReturnType != typeof(string)
                || args.Length is < 1 or > 2 || args.Any(p => p.ParameterType != typeof(string)))
                throw new ArgumentException($"Unsupported feature signature: {method.Name}");

            Func<string[], string> invoke;
            if (args.Length == 1)
            {
                var one = method.CreateDelegate<Func<string, string>>();
                invoke = values => one(values[0]);
            }
            else
            {
                var two = method.CreateDelegate<Func<string, string, string>>();
                invoke = values => two(values[0], values[1]);
            }

            if (!entries.TryAdd(method.Name, new Feature(method.Name, args.Length, invoke)))
                throw new ArgumentException($"Ambiguous feature name: {method.Name}");
        }
    }
}
