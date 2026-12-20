use std::collections::HashMap;

struct Desk {
    titles: HashMap<u32, String>,
    links: HashMap<u32, u32>,
    delivery: Option<u32>,
    key: Option<u32>,
    calls: u32,
}

impl Desk {
    fn open(&mut self, ticket: u32) -> Result<String, String> {
        let target = self.links.get(&ticket).copied().unwrap_or(ticket);
        self.read(self.delivery.unwrap_or(target))
    }

    fn direct(&mut self, ticket: u32) -> Result<String, String> {
        self.read(self.delivery.unwrap_or(ticket))
    }

    fn other(&mut self, ticket: u32) -> Result<String, String> {
        let target = self.links.get(&7).copied().unwrap_or(ticket);
        self.read(self.delivery.unwrap_or(target))
    }

    fn default_to_other(&mut self, ticket: u32) -> Result<String, String> {
        let target = self.links.get(&ticket).copied().unwrap_or(99);
        self.read(self.delivery.unwrap_or(target))
    }

    fn read(&mut self, ticket: u32) -> Result<String, String> {
        self.calls += 1;
        self.titles.get(&self.key.unwrap_or(ticket)).cloned().ok_or_else(|| "absent".into())
    }

    fn run(&mut self, label: &str, request: fn(&mut Desk, u32) -> Result<String, String>,
           ticket: u32, delivery: Option<u32>, key: Option<u32>) {
        self.delivery = delivery;
        self.key = key;
        self.calls = 0;
        let result = request(self, ticket).unwrap_or_else(|error| error);
        println!("{label} | {result} | {}", self.calls);
    }
}

fn main() {
    let mut desk = Desk {
        titles: HashMap::from([(42, "Mira".into()), (99, "Leo".into()), (77, "Ari".into())]),
        links: HashMap::new(),
        delivery: None, key: None, calls: 0,
    };
    desk.run("unchanged", Desk::open, 42, None, None);
    desk.links.insert(7, 99);
    desk.run("unrelated source", Desk::open, 42, Some(99), None);
    desk.run("wrong key", Desk::other, 42, Some(99), None);
    desk.run("wrong default", Desk::default_to_other, 42, None, None);
    desk.links.insert(42, 99);
    desk.run("recorded merge", Desk::open, 42, Some(99), None);
    desk.run("other operation", Desk::direct, 42, Some(99), None);
    desk.run("stale original", Desk::open, 42, Some(42), None);
    desk.run("wrong target", Desk::open, 42, Some(77), None);
    desk.links.insert(99, 77);
    desk.run("second hop", Desk::open, 42, Some(77), None);
    desk.run("one hop", Desk::open, 42, None, None);
    desk.run("worker switch", Desk::open, 42, Some(99), Some(77));
    desk.run("new request", Desk::open, 99, Some(77), None);
    desk.links.remove(&42);
    desk.run("revoked", Desk::open, 42, Some(99), None);
    desk.links.insert(42, 77);
    desk.run("outdated delivery", Desk::open, 42, Some(99), None);
    desk.run("bad record", Desk::open, 42, Some(77), None);
    desk.links.clear();
    desk.run("fresh", Desk::open, 42, Some(42), None);
}
