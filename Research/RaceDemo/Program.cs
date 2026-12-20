using System;
using System.Collections.Generic;

// Each lowercase event must occur before its uppercase partner.
static IEnumerable<string> Orders(string prefix = "")
{
    if (prefix.Length == 6)
    {
        yield return prefix;
        yield break;
    }

    foreach (char step in "aAbBrR")
    {
        if (prefix.Contains(step)) continue;
        if (char.IsUpper(step) && !prefix.Contains(char.ToLowerInvariant(step)))
            continue;

        foreach (string order in Orders(prefix + step))
            yield return order;
    }
}

foreach (string rule in new[] { "signal", "early", "atomic", "deny" })
{
    int total = 0, late = 0, duplicate = 0, missed = 0;

    foreach (string order in Orders())
    {
        bool revoked = false, warned = false;
        bool readyA = false, readyB = false;
        bool tooLate = false, hadChance = false;
        int writes = 0;

        foreach (char step in order)
        {
            if (step == 'r') revoked = true;
            else if (step == 'R') warned = true;
            else if (step == 'a') readyA = !revoked && writes == 0;
            else if (step == 'b') readyB = !revoked && writes == 0;
            else
            {
                if (!revoked) hadChance = true;

                bool allow = rule switch
                {
                    "signal" => !warned && writes == 0,
                    "early" => step == 'A' ? readyA : readyB,
                    "atomic" => !revoked && writes == 0,
                    _ => false
                };

                if (allow)
                {
                    writes++;
                    if (revoked) tooLate = true;
                }
            }
        }

        total++;
        if (tooLate) late++;
        if (writes > 1) duplicate++;
        if (hadChance && writes == 0) missed++;
    }

    Console.WriteLine($"{rule}: {total} orders, {late} late, " +
                      $"{duplicate} duplicate, {missed} missed.");
}
