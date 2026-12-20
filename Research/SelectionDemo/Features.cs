public static class Features
{
    public static string Preview(string text) =>
        text.Split('\r', '\n')[0];

    public static string Compare(string left, string right) =>
        Preview(left) + " / " + Preview(right);
}
