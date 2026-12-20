import java.util.HashMap;
import java.util.Map;
import java.util.function.IntFunction;

public class Desk {
    private final Map<Integer, String> titles = Map.of(42, "Mira", 99, "Leo", 77, "Ari");
    private final Map<Integer, Integer> links = new HashMap<>();
    private Integer delivery, key;
    private int calls;

    String open(int ticket) {
        int target = links.getOrDefault(ticket, ticket);
        return read(delivery == null ? target : delivery);
    }

    String direct(int ticket) {
        return read(delivery == null ? ticket : delivery);
    }

    String other(int ticket) {
        int target = links.getOrDefault(7, ticket);
        return read(delivery == null ? target : delivery);
    }

    String defaultToOther(int ticket) {
        int target = links.getOrDefault(ticket, 99);
        return read(delivery == null ? target : delivery);
    }

    String read(int ticket) {
        calls++;
        return titles.get(key == null ? ticket : key);
    }

    void run(String label, IntFunction<String> request, int ticket, Integer delivery, Integer key) {
        this.delivery = delivery;
        this.key = key;
        calls = 0;
        String result;
        try { result = request.apply(ticket); }
        catch (SecurityException ex) { result = ex.getMessage(); }
        System.out.println(label + " | " + result + " | " + calls);
    }

    public static void main(String[] args) {
        var desk = new Desk();
        desk.run("unchanged", desk::open, 42, null, null);
        desk.links.put(7, 99);
        desk.run("unrelated source", desk::open, 42, 99, null);
        desk.run("wrong key", desk::other, 42, 99, null);
        desk.run("wrong default", desk::defaultToOther, 42, null, null);
        desk.links.put(42, 99);
        desk.run("recorded merge", desk::open, 42, 99, null);
        desk.run("other operation", desk::direct, 42, 99, null);
        desk.run("stale original", desk::open, 42, 42, null);
        desk.run("wrong target", desk::open, 42, 77, null);
        desk.links.put(99, 77);
        desk.run("second hop", desk::open, 42, 77, null);
        desk.run("one hop", desk::open, 42, null, null);
        desk.run("worker switch", desk::open, 42, 99, 77);
        desk.run("new request", desk::open, 99, 77, null);
        desk.links.remove(42);
        desk.run("revoked", desk::open, 42, 99, null);
        desk.links.put(42, 77);
        desk.run("outdated delivery", desk::open, 42, 99, null);
        desk.run("bad record", desk::open, 42, 77, null);
        desk.links.clear();
        desk.run("fresh", desk::open, 42, 42, null);
    }
}
