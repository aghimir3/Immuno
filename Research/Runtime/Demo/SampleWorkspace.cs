using Features;
using Platform;

namespace Demo;

internal static class SampleWorkspace
{
    // Fictional accounts replace a real sign-in and picker in this local demo.
    public static Immuno Create()
    {
        var immuno = new Immuno(typeof(Documents), explain: true);

        immuno.Store.Save(42, "Mira's report\nAn unfinished draft.");
        immuno.Store.Save(99, "Team calendar\nPlanning on Friday.");
        immuno.Store.Grant("Mira", 42);
        immuno.Store.Grant("Mira", 99);
        immuno.Store.Grant("Leo", 99);
        return immuno;
    }
}
