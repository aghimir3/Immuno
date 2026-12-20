"""A tiny ticket desk. The delivery can change a previously chosen ID."""
from __future__ import annotations
from pathlib import Path
from threading import Event


class TicketDesk:
    def __init__(self):
        self.titles: dict[int, str] = {42: "Mira", 99: "Leo"}
        self.next_id: int | None = None

    def show(self, ticket: int) -> str:
        ticket = self.next_id if self.next_id is not None else ticket
        return self.titles[ticket]

    def fallback(self, ticket: int) -> str:
        try:
            return self.titles.get(self.next_id or ticket, "absent")
        except PermissionError:
            return "fallback"

    def change(self, ticket: int) -> str:
        old = self.titles[ticket]
        self.titles[ticket] = "Updated"
        return old

    def render(self, ticket: int, cancel: Event) -> str:
        label = self.titles[ticket]
        cancel.set()
        return label


def file_title(name: str) -> str:
    return open(name, encoding="utf-8").read().strip()


def redact(labels: list[str]) -> list[str]:
    labels[0] = "Changed"
    return labels


def normalize(label: str) -> str:
    return label.strip().upper()


def display(label, work):
    try:
        print(label + " | " + work())
    except PermissionError as error:
        print(label + " | " + str(error).split(":")[0])


if __name__ == "__main__":
    desk = TicketDesk()
    display("Original selection", lambda: desk.show(42))
    desk.next_id = 99
    display("Changed delivery", lambda: desk.show(42))
    display("Catch and continue", lambda: desk.fallback(42))
    desk.next_id = None
    display("Other job", lambda: desk.show(99))
    display("Change during rendering", lambda: desk.change(42))
    display("Fresh request", lambda: desk.show(42))
    display("Cancel before release", lambda: desk.render(99, Event()))
    display("Unselected file", lambda: file_title(str(Path(__file__).with_name("fixture.txt"))))
    display("Change input array", lambda: redact(["Original"])[0])
    display("Normal delegate", lambda: normalize("  ready  "))
