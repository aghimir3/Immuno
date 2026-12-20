using System.Reflection;
using System.Text.Json;
using Observed.Platform;

namespace Observed;

public sealed record Binding(string Project, string Type, string Method, int Inputs, bool JsonArray)
{
    public string Action => $"{Project}::{Type}.{Method}";
}

public static class GeneratedImmuno
{
    // The trusted host chooses an actual type once. Only its discovered
    // compatible methods become actions. No source file can grant itself access.
    public static Immuno For(Type approved, bool explain = false) =>
        new Immuno(Connect(approved), explain);

    internal static IEnumerable<Feature> Connect(Type approved)
    {
        var items = Discovered.All.Where(x => x.Type == approved.FullName).ToArray();
        if (items.Length == 0 || items.Select(x => x.Project).Distinct().Count() != 1 ||
            !approved.IsPublic || !approved.IsClass || approved.ContainsGenericParameters)
            throw new ArgumentException("No unambiguous candidates for that type. Regenerate or use the bridge.");
        foreach (var item in items)
        {
            var dataType = item.JsonArray ? typeof(string[]) : typeof(string);
            var methods = approved.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == item.Method && m.ReturnType == dataType &&
                    !m.IsGenericMethod && !m.IsSpecialName &&
                    m.GetParameters().Length == item.Inputs &&
                    m.GetParameters().All(p => p.ParameterType == dataType && !p.IsOptional))
                .ToArray();
            if (methods.Length != 1) throw new ArgumentException("Compiled shape changed. Regenerate and review.");
            Func<string[], string> invoke;
            if (item.JsonArray)
            {
                // One previously authorized JSON document. Never infer field-level grants.
                var transform = methods[0].CreateDelegate<Func<string?[], string?[]>>();
                invoke = values =>
                {
                    var fields = JsonSerializer.Deserialize<string?[]>(values[0]) ?? throw new JsonException();
                    var result = transform(fields) ?? throw new InvalidOperationException();
                    return JsonSerializer.Serialize(result);
                };
            }
            else if (item.Inputs == 1)
            {
                var call = methods[0].CreateDelegate<Func<string, string>>();
                invoke = values => call(values[0]);
            }
            else
            {
                var call = methods[0].CreateDelegate<Func<string, string, string>>();
                invoke = values => call(values[0], values[1]);
            }
            yield return new Feature(item.Method, item.Inputs, invoke);
        }
    }
}
