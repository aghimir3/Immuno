namespace Features;

// This is the entire feature layer. It references no platform code.
public static class Documents
{
    public static string Preview(string text) =>
        text.Split('\r', '\n')[0];

    public static string Compare(string left, string right) =>
        Preview(left) + " / " + Preview(right);

    public static string WordCount(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length.ToString();
}
