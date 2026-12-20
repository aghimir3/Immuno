use std::collections::HashMap;

struct Desk {
    titles: HashMap<u32, String>,
    delivery: Option<u32>,
    key: Option<u32>,
    calls: u32,
}

impl Desk {
    fn open(&mut self, ticket: u32) -> Result<String, String> {
        self.read(self.delivery.unwrap_or(ticket))
    }

    fn forward(&mut self, mut ticket: u32) -> Result<String, String> {
        ticket = self.delivery.unwrap_or(ticket);
        self.read(ticket)
    }

    fn redirect(&mut self, ticket: u32) -> Result<String, String> {
        self.read(ticket + 57)
    }

    fn read(&mut self, ticket: u32) -> Result<String, String> {
        self.calls += 1;
        self.titles.get(&self.key.unwrap_or(ticket)).cloned().ok_or_else(|| "absent".into())
    }

    fn run(&mut self, label: &str, request: fn(&mut Desk, u32) -> Result<String, String>, id: u32) {
        self.calls = 0;
        let result = request(self, id).unwrap_or_else(|error| error);
        println!("{label} | {result} | {}", self.calls);
    }
}

fn main() {
    let mut desk = Desk {
        titles: HashMap::from([(42, "Mira".into()), (99, "Leo".into())]),
        delivery: None, key: None, calls: 0,
    };
    let ids = [42, 99];
    for selected in ids {
        for delivered in ids {
            for key in ids {
                desk.delivery = Some(delivered);
                desk.key = Some(key);
                desk.run(&format!("{selected} {delivered} {key}"), Desk::open, selected);
            }
        }
    }
    desk.key = None;
    desk.run("reassigned", Desk::forward, 42);
    desk.run("redirect", Desk::redirect, 42);
    desk.run("merged", Desk::open, 42);
    desk.delivery = None;
    desk.run("upstream", Desk::open, 99);
    desk.run("fresh", Desk::open, 42);
}
