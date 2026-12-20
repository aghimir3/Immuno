var desk = new Desk();
void Run(string label, Func<string> request)
{
    desk.Calls = 0;
    string result;
    try { result = request(); }
    catch (System.Security.SecurityException ex) { result = ex.Message.Split(':')[0]; }
    Console.WriteLine($"{label} | {result} | {desk.Calls}");
}

int[] ids = [42, 99];
foreach (int selected in ids)
foreach (int delivered in ids)
foreach (int key in ids)
{
    desk.Delivery = delivered;
    desk.Key = key;
    Run($"{selected} {delivered} {key}", () => desk.Open(selected));
}
desk.Key = null;
Run("reassigned", () => desk.Forward(42));
Run("redirect", () => desk.Redirect(42));
Run("merged", () => desk.Open(42));
desk.Delivery = null;
Run("upstream", () => desk.Open(99));
Run("fresh", () => desk.Open(42));

public class Desk
{
    private readonly Dictionary<int, string> titles = new() { [42] = "Mira", [99] = "Leo" };
    public int? Delivery, Key;
    public int Calls;

    public string Open(int ticket) => Read(Delivery ?? ticket);

    public string Forward(int ticket)
    {
        ticket = Delivery ?? ticket;
        return Read(ticket);
    }

    public string Redirect(int ticket) => Read(ticket + 57);

    public string Read(int ticket)
    {
        Calls++;
        return titles[Key ?? ticket];
    }
}
