using System.Text.Json;

namespace Seedling;

public sealed record Example(string?[] Input, string?[] Output);

public sealed record Seed(string[] Inputs, string[] Outputs, Example[] Examples)
{
    public void Validate()
    {
        if (Inputs is not { Length: >= 1 and <= 6 } ||
            Outputs is not { Length: >= 1 and <= 6 } ||
            Examples is not { Length: >= 1 and <= 64 })
            throw new InvalidDataException("Supply 1-6 inputs, 1-6 outputs and 1-64 ordinary examples.");

        foreach (var labels in new[] { Inputs, Outputs })
            if (labels.Any(string.IsNullOrWhiteSpace) || labels.Distinct().Count() != labels.Length)
                throw new InvalidDataException("Each list of labels needs unique, nonempty names.");

        foreach (var row in Examples)
        {
            Check(row);
            if (row.Input.Any(value => value is null))
                throw new InvalidDataException("Use complete rows for ordinary examples.");
        }
    }

    public void Check(Example row)
    {
        if (row?.Input?.Length != Inputs.Length || row.Output?.Length != Outputs.Length)
            throw new InvalidDataException("An example has the wrong number of fields.");
    }
}

public static class Data
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        { WriteIndented = true };

    public static T Read<T>(string file) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(file), Json)
        ?? throw new InvalidDataException($"No data in {file}");

    public static void Write<T>(string file, T value) =>
        File.WriteAllText(file, JsonSerializer.Serialize(value, Json) + Environment.NewLine);
}
