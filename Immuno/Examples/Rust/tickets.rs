use std::collections::HashMap;

struct TicketDesk {
    titles: HashMap<u32, String>,
    next_id: Option<u32>,
}

impl TicketDesk {
    fn show(&self, mut ticket: u32) -> Result<String, String> {
        ticket = self.next_id.unwrap_or(ticket);
        self.titles.get(&ticket).cloned().ok_or_else(|| "absent".into())
    }

    fn fallback(&self, ticket: u32) -> Option<String> {
        let key = self.next_id.unwrap_or(ticket);
        self.titles.get(&key).cloned().or(Some("fallback".into()))
    }
}

fn display(label: &str, result: Result<String, String>) {
    println!("{label} | {}", result.unwrap_or_else(|error| error));
}

fn main() {
    let mut desk = TicketDesk {
        titles: HashMap::from([(42, "Mira".into()), (99, "Leo".into())]),
        next_id: None,
    };
    display("Original selection", desk.show(42));
    desk.next_id = Some(99);
    display("Changed delivery", desk.show(42));
    display("Fallback", desk.fallback(42).ok_or("None".into()));
    desk.next_id = None;
    display("Other job", desk.show(99));
    display("Missing ticket", desk.show(7));
    display("Fresh request", desk.show(42));
}
