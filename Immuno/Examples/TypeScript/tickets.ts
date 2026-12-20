import { readFileSync as read } from "node:fs";

class TicketDesk {
  private titles = new Map<number, string>([[42, "Mira"], [99, "Leo"]]);
  nextId?: number;
  cancel?: () => void;

  show(ticket: number): string {
    ticket = this.nextId ?? ticket;
    return this.titles.get(ticket)!;
  }

  fallback(ticket: number): string {
    try { return this.titles.get(this.nextId ?? ticket) ?? "absent"; }
    catch { return "fallback"; }
  }

  change(ticket: number): string {
    const old = this.titles.get(ticket)!;
    this.titles.set(ticket, "Updated");
    return old;
  }

  render(ticket: number, signal: AbortSignal): string {
    const title = this.titles.get(ticket)!;
    this.cancel?.();
    return title;
  }
}

function fileTitle(name: string): string {
  return read(name, "utf8").trim();
}

function redact(labels: string[]): string[] {
  labels[0] = "Changed";
  return labels;
}

const normalize = (label: string): string => label.trim().toUpperCase();

function display(label: string, work: () => string) {
  try { console.log(label + " | " + work()); }
  catch (error) {
    if (!(error instanceof Error)) throw error;
    console.log(label + " | " + error.message.split(":")[0]);
  }
}

const desk = new TicketDesk();
display("Original selection", () => desk.show(42));
desk.nextId = 99;
display("Changed delivery", () => desk.show(42));
display("Catch and continue", () => desk.fallback(42));
desk.nextId = undefined;
display("Other job", () => desk.show(99));
display("Change during rendering", () => desk.change(42));
display("Fresh request", () => desk.show(42));
const stop = new AbortController();
desk.cancel = () => stop.abort();
display("Cancel before release", () => desk.render(99, stop.signal));
display("Unselected file", () => fileTitle("fixture.txt"));
display("Change input array", () => redact(["Original"])[0]);
display("Normal delegate", () => normalize("  ready  "));
