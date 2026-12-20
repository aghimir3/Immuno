namespace Tests;

// Synthetic features expose otherwise hidden timing and call counts to the tests.
internal static class Probe
{
    internal static int Calls;
    internal static readonly ManualResetEventSlim Entered = new();
    internal static readonly ManualResetEventSlim Resume = new();

    public static string Upper(string text) => text.ToUpperInvariant();

    public static string CountCalls(string text)
    {
        Calls++;
        return "OK";
    }

    public static string SlowFirst(string text)
    {
        if (Entered.IsSet) return "fresh";
        Entered.Set();
        if (!Resume.Wait(10000)) throw new TimeoutException();
        return "late";
    }

    public static string Fail(string text) => throw new InvalidOperationException(text);
}

internal static class Unsupported
{
    public static string ByNumber(int id) => id.ToString();
}
