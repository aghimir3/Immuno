using System;

// Each bit represents one place to check before making a result visible.
const int AtRestart = 1, AtRelease = 2, CurrentAttempt = 4, Unused = 8;

var examples = new[]
{
    new Case(true,  true,  true,  true,  true),  // Normal release
    new Case(false, false, true,  true,  false), // Already revoked
    new Case(true,  true,  false, true,  false), // Retired attempt
    new Case(true,  true,  true,  false, false), // Duplicate
    new Case(true,  false, true,  true,  false)  // Revoked during recovery
};

bool Allows(int plan, Case job)
{
    if ((plan & AtRestart) != 0 && !job.OpenAtRestart) return false;
    if ((plan & AtRelease) != 0 && !job.OpenAtRelease) return false;
    if ((plan & CurrentAttempt) != 0 && !job.Current) return false;
    if ((plan & Unused) != 0 && !job.Unused) return false;
    return true;
}

// Search at design time. Cost here is only the number of checks.
foreach (int trainingSize in new[] { 4, 5 })
{
    Console.WriteLine($"Using {trainingSize} examples:");
    for (int cost = 0; cost <= 4; cost++)
    {
        bool found = false;
        for (int plan = 0; plan < 16; plan++)
        {
            int checks = 0;
            for (int bit = 1; bit <= 8; bit *= 2)
                if ((plan & bit) != 0) checks++;
            if (checks != cost) continue;

            bool fits = true;
            for (int i = 0; i < trainingSize; i++)
                if (Allows(plan, examples[i]) != examples[i].Allow) fits = false;
            if (!fits) continue;

            found = true;
            int wrong = 0, tested = 0;
            for (int state = 0; state < 16; state++)
            {
                bool start = (state & AtRestart) != 0;
                bool now = (state & AtRelease) != 0;
                if (!start && now) continue; // A closed job stays closed.
                bool current = (state & CurrentAttempt) != 0;
                bool unused = (state & Unused) != 0;
                bool expected = now && current && unused;
                var job = new Case(start, now, current, unused, expected);
                if (Allows(plan, job) != expected) wrong++;
                tested++;
            }

            string when = (plan & AtRestart) != 0 ? "restart" : "release";
            Console.WriteLine($"  {when}, {cost} checks: {wrong}/{tested} wrong");
        }
        if (found) break;
    }
}

record Case(bool OpenAtRestart, bool OpenAtRelease, bool Current,
            bool Unused, bool Allow);
