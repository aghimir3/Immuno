class Desk {
  private titles = new Map<number, string>([[42, "Mira"], [99, "Leo"], [77, "Ari"]]);
  readonly links = new Map<number, number>();
  delivery?: number;
  key?: number;
  calls = 0;

  open(ticket: number): string {
    const target = this.links.get(ticket) ?? ticket;
    return this.read(this.delivery ?? target);
  }

  direct(ticket: number): string {
    return this.read(this.delivery ?? ticket);
  }

  other(ticket: number): string {
    const target = this.links.get(7) ?? ticket;
    return this.read(this.delivery ?? target);
  }

  defaultToOther(ticket: number): string {
    const target = this.links.get(ticket) ?? 99;
    return this.read(this.delivery ?? target);
  }

  read(ticket: number): string {
    this.calls++;
    return this.titles.get(this.key ?? ticket)!;
  }
}

const desk = new Desk();
function run(label: string, request: (id: number) => string, ticket: number,
             delivery?: number, key?: number) {
  desk.delivery = delivery;
  desk.key = key;
  desk.calls = 0;
  let result: string;
  try { result = request.call(desk, ticket); }
  catch (error) {
    if (!(error instanceof Error)) throw error;
    result = error.message.split(":")[0];
  }
  console.log(label + " | " + result + " | " + desk.calls);
}

run("unchanged", desk.open, 42, undefined);
desk.links.set(7, 99);
run("unrelated source", desk.open, 42, 99);
run("wrong key", desk.other, 42, 99);
run("wrong default", desk.defaultToOther, 42, undefined);
desk.links.set(42, 99);
run("recorded merge", desk.open, 42, 99);
run("other operation", desk.direct, 42, 99);
run("stale original", desk.open, 42, 42);
run("wrong target", desk.open, 42, 77);
desk.links.set(99, 77);
run("second hop", desk.open, 42, 77);
run("one hop", desk.open, 42, undefined);
run("worker switch", desk.open, 42, 99, 77);
run("new request", desk.open, 99, 77);
desk.links.delete(42);
run("revoked", desk.open, 42, 99);
desk.links.set(42, 77);
run("outdated delivery", desk.open, 42, 99);
run("bad record", desk.open, 42, 77);
desk.links.clear();
run("fresh", desk.open, 42, 42);
