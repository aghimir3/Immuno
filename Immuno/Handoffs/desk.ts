class Desk {
  private titles = new Map<number, string>([[42, "Mira"], [99, "Leo"]]);
  delivery?: number;
  key?: number;
  calls = 0;

  open(ticket: number): string {
    return this.read(this.delivery ?? ticket);
  }

  forward(ticket: number): string {
    ticket = this.delivery ?? ticket;
    return this.read(ticket);
  }

  redirect(ticket: number): string {
    return this.read(ticket + 57);
  }

  read(ticket: number): string {
    this.calls++;
    return this.titles.get(this.key ?? ticket)!;
  }
}

const desk = new Desk();
function run(label: string, request: () => string) {
  desk.calls = 0;
  let result: string;
  try { result = request(); }
  catch (error) {
    if (!(error instanceof Error)) throw error;
    result = error.message.split(":")[0];
  }
  console.log(label + " | " + result + " | " + desk.calls);
}

const ids = [42, 99];
for (const selected of ids) for (const delivered of ids) for (const key of ids) {
  desk.delivery = delivered;
  desk.key = key;
  run([selected, delivered, key].join(" "), () => desk.open(selected));
}
desk.key = undefined;
run("reassigned", () => desk.forward(42));
run("redirect", () => desk.redirect(42));
run("merged", () => desk.open(42));
desk.delivery = undefined;
run("upstream", () => desk.open(99));
run("fresh", () => desk.open(42));
