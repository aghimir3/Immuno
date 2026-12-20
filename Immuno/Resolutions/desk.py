class Desk:
    def __init__(self):
        self.titles: dict[int, str] = {42: "Mira", 99: "Leo", 77: "Ari"}
        self.links: dict[int, int] = {}
        self.delivery = self.key = None
        self.calls = 0

    def open(self, ticket: int) -> str:
        target = self.links.get(ticket, ticket)
        return self.read(self.delivery if self.delivery is not None else target)

    def direct(self, ticket: int) -> str:
        return self.read(self.delivery if self.delivery is not None else ticket)

    def other(self, ticket: int) -> str:
        target = self.links.get(7, ticket)
        return self.read(self.delivery if self.delivery is not None else target)

    def default_to_other(self, ticket: int) -> str:
        target = self.links.get(ticket, 99)
        return self.read(self.delivery if self.delivery is not None else target)

    def read(self, ticket: int) -> str:
        self.calls += 1
        return self.titles[self.key if self.key is not None else ticket]


desk = Desk()


def run(label, request, ticket, delivery, key=None):
    desk.delivery, desk.key, desk.calls = delivery, key, 0
    try:
        result = request(ticket)
    except PermissionError as error:
        result = str(error).split(":")[0]
    print(f"{label} | {result} | {desk.calls}")


run("unchanged", desk.open, 42, None)
desk.links[7] = 99
run("unrelated source", desk.open, 42, 99)
run("wrong key", desk.other, 42, 99)
run("wrong default", desk.default_to_other, 42, None)
desk.links[42] = 99
run("recorded merge", desk.open, 42, 99)
run("other operation", desk.direct, 42, 99)
run("stale original", desk.open, 42, 42)
run("wrong target", desk.open, 42, 77)
desk.links[99] = 77
run("second hop", desk.open, 42, 77)
run("one hop", desk.open, 42, None)
run("worker switch", desk.open, 42, 99, 77)
run("new request", desk.open, 99, 77)
del desk.links[42]
run("revoked", desk.open, 42, 99)
desk.links[42] = 77
run("outdated delivery", desk.open, 42, 99)
run("bad record", desk.open, 42, 77)
desk.links.clear()
run("fresh", desk.open, 42, 42)
