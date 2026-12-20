using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Observed;
using Observed.Platform;

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    PropertyNameCaseInsensitive = false
};
if (args.Length == 0 || args is ["--help"])
{
    Console.WriteLine("""
        --list                                  Show discovered candidates without loading code
        --self-test                             Exercise the generated runtime locally
        --stdio --bind TRUSTED.dll Namespace.Class
        --stdio --external ActionName 1         One or two text inputs for any host language
        Use a private parent process. Never forward remote commands to this interface.
        """);
    return 0;
}
if (args is ["--list"])
{
    foreach (var binding in Discovered.All) Console.WriteLine(JsonSerializer.Serialize(binding, json));
    return 0;
}
if (args is ["--self-test"]) return SelfTest.Run();
if (args.Length < 4 || args[0] != "--stdio" || (args.Length-1) % 3 != 0) return 2;

Console.InputEncoding = new UTF8Encoding(false);
Console.OutputEncoding = new UTF8Encoding(false);
var replies = Console.Out;
// Ordinary writes from cooperative native methods must not interleave with the protocol.
Console.SetOut(TextWriter.Null);
Broker broker;
try
{
    var actions = new List<Feature>();
    var external = new HashSet<string>(StringComparer.Ordinal);
    for (int i = 1; i < args.Length; i += 3)
    {
        var value = args[i+1];
        var spec = args[i+2];
        if (args[i] == "--bind")
        {
            // Explicitly chosen, trusted, already-built code only.
            var assembly = Assembly.LoadFrom(Path.GetFullPath(value));
            var type = assembly.GetType(spec, throwOnError: true)!;
            if (type.Assembly != assembly) throw new ArgumentException();
            actions.AddRange(GeneratedImmuno.Connect(type));
        }
        else if (args[i] == "--external" && spec is "1" or "2")
        {
            external.Add(value);
            actions.Add(new Feature(value, int.Parse(spec), null));
        }
        else throw new ArgumentException();
    }
    broker = new Broker(new Immuno(actions, false), external);
}
catch (Exception)
{
    Console.Error.WriteLine("Binding refused. Check the approved type, matching build, unique names and arities.");
    return 2;
}

while (Console.ReadLine() is string line)
{
    Reply response;
    try
    {
        Command? request = JsonSerializer.Deserialize<Command>(line, json);
        response = request == null ? Broker.Refuse() : broker.Handle(request);
    }
    catch (Exception ex) when (ex is ArgumentException or JsonException or InvalidOperationException)
    {
        response = Broker.Refuse();
    }
    replies.WriteLine(JsonSerializer.Serialize(response, json));
    replies.Flush();
}
return 0;
