import java.util.Map;
import java.util.function.Supplier;

public class TicketDesk {
    private final Map<Integer, String> titles = Map.of(42, "Mira", 99, "Leo");
    private Integer nextId;

    String show(int ticket) {
        ticket = nextId == null ? ticket : nextId;
        return titles.get(ticket);
    }

    String fallback(int ticket) {
        try {
            return this.titles.getOrDefault(nextId == null ? ticket : nextId, "absent");
        } catch (SecurityException ignored) {
            return "fallback";
        }
    }

    static void display(String label, Supplier<String> request) {
        try {
            System.out.println(label + " | " + request.get());
        } catch (SecurityException stopped) {
            System.out.println(label + " | " + stopped.getMessage());
        }
    }

    public static void main(String[] args) {
        var desk = new TicketDesk();
        display("Original selection", () -> desk.show(42));
        desk.nextId = 99;
        display("Changed delivery", () -> desk.show(42));
        display("Catch and continue", () -> desk.fallback(42));
        desk.nextId = null;
        display("Other job", () -> desk.show(99));
        display("Missing ticket", () -> desk.fallback(7));
        display("Fresh request", () -> desk.show(42));
    }
}
