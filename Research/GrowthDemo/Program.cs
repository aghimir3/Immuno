using System;
using System.Collections.Generic;

// The library is trusted code. Each part names what it needs and produces.
var library = new[]
{
    new Part("title", "document", text => text.Split('\r', '\n')[0]),
    new Part("capitals", "title", text => text.ToUpperInvariant())
};

var rules = new Rules(12, new[] { "title", "capitals" });
var strict = new Rules(12, new[] { "title" });
string document = "June meeting notes\nPrivate details";

Show("title", rules);
Show("capitals", rules);
Show("capitals", strict);

void Show(string goal, Rules policy)
{
    try
    {
        var preview = Grow(goal, policy, library);
        Console.WriteLine(preview(document));
    }
    catch (InvalidOperationException error)
    {
        Console.WriteLine(error.Message);
    }
}

static Func<string, string> Grow(string goal, Rules policy, Part[] library)
{
    if (policy.Limit < 1 || goal == "document")
        throw new InvalidOperationException("Invalid preview request.");

    // Work backward until we reach the input the app already has.
    var plan = new List<Part>();
    string need = goal;
    while (need != "document")
    {
        if (!Array.Exists(policy.Allowed, name => name == need))
            throw new InvalidOperationException("Blocked. Cannot use " + need + ".");

        var part = Array.Find(library, item => item.Makes == need);
        if (part == null || plan.Contains(part))
            throw new InvalidOperationException("Missing part or circular dependency.");

        plan.Insert(0, part);
        need = part.Needs;
    }

    // Return a working function. The host always applies the output limit.
    return text =>
    {
        foreach (var part in plan)
            text = part.Run(text);

        return text.Substring(0, Math.Min(text.Length, policy.Limit));
    };
}

record Part(string Makes, string Needs, Func<string, string> Run);
record Rules(int Limit, string[] Allowed);
