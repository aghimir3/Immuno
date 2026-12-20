var desk = new Desk();
void Run(string label, Func<int, string> request, int ticket, int? delivery, int? key = null)
{
    desk.Delivery = delivery;
    desk.Key = key;
    desk.Calls = 0;
    string result;
    try { result = request(ticket); }
    catch (System.Security.SecurityException ex) { result = ex.Message.Split(':')[0]; }
    Console.WriteLine($"{label} | {result} | {desk.Calls}");
}

Run("unchanged", desk.Open, 42, null);
desk.Links[7] = 99;
Run("unrelated source", desk.Open, 42, 99);
Run("wrong key", desk.Other, 42, 99);
Run("wrong default", desk.DefaultToOther, 42, null);
desk.Links[42] = 99;
Run("recorded merge", desk.Open, 42, 99);
Run("other operation", desk.Direct, 42, 99);
Run("stale original", desk.Open, 42, 42);
Run("wrong target", desk.Open, 42, 77);
desk.Links[99] = 77;
Run("second hop", desk.Open, 42, 77);
Run("one hop", desk.Open, 42, null);
Run("worker switch", desk.Open, 42, 99, 77);
Run("new request", desk.Open, 99, 77);
desk.Links.Remove(42);
Run("revoked", desk.Open, 42, 99);
desk.Links[42] = 77;
Run("outdated delivery", desk.Open, 42, 99);
Run("bad record", desk.Open, 42, 77);
desk.Links.Clear();
Run("fresh", desk.Open, 42, 42);

public class Desk
{
    private readonly Dictionary<int, string> titles = new() { [42] = "Mira", [99] = "Leo", [77] = "Ari" };
    public readonly Dictionary<int, int> Links = new();
    public int? Delivery, Key;
    public int Calls;

    public string Open(int ticket)
    {
        var target = Links.GetValueOrDefault(ticket, ticket);
        return Read(Delivery ?? target);
    }

    public string Direct(int ticket) => Read(Delivery ?? ticket);

    public string Other(int ticket)
    {
        var target = Links.GetValueOrDefault(7, ticket);
        return Read(Delivery ?? target);
    }

    public string DefaultToOther(int ticket)
    {
        var target = Links.GetValueOrDefault(ticket, 99);
        return Read(Delivery ?? target);
    }

    public string Read(int ticket)
    {
        Calls++;
        return titles[Key ?? ticket];
    }
}
