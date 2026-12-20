import java.util.Map;
import java.util.function.Supplier;

public class Desk {
    private final Map<Integer, String> titles = Map.of(42, "Mira", 99, "Leo");
    private Integer delivery, key;
    private int calls;

    String open(int ticket) {
        return read(delivery == null ? ticket : delivery);
    }

    String forward(int ticket) {
        ticket = delivery == null ? ticket : delivery;
        return read(ticket);
    }

    String redirect(int ticket) {
        return read(ticket + 57);
    }

    String read(int ticket) {
        calls++;
        return titles.get(key == null ? ticket : key);
    }

    void run(String label, Supplier<String> request) {
        calls = 0;
        String result;
        try { result = request.get(); }
        catch (SecurityException ex) { result = ex.getMessage(); }
        System.out.println(label + " | " + result + " | " + calls);
    }

    public static void main(String[] args) {
        var desk = new Desk();
        int[] ids = {42, 99};
        for (int selected : ids) for (int delivered : ids) for (int key : ids) {
            desk.delivery = delivered;
            desk.key = key;
            desk.run(selected + " " + delivered + " " + key, () -> desk.open(selected));
        }
        desk.key = null;
        desk.run("reassigned", () -> desk.forward(42));
        desk.run("redirect", () -> desk.redirect(42));
        desk.run("merged", () -> desk.open(42));
        desk.delivery = null;
        desk.run("upstream", () -> desk.open(99));
        desk.run("fresh", () -> desk.open(42));
    }
}
