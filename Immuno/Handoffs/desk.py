class Desk:
    def __init__(self):
        self.titles: dict[int, str] = {42: "Mira", 99: "Leo"}
        self.delivery = self.key = None
        self.calls = 0

    def open(self, ticket: int) -> str:
        return self.read(self.delivery if self.delivery is not None else ticket)

    def forward(self, ticket: int) -> str:
        ticket = self.delivery if self.delivery is not None else ticket
        return self.read(ticket)

    def redirect(self, ticket: int) -> str:
        return self.read(ticket + 57)

    def read(self, ticket: int) -> str:
        self.calls += 1
        return self.titles[self.key if self.key is not None else ticket]


desk = Desk()


def run(label, request, selected):
    desk.calls = 0
    try:
        result = request(selected)
    except PermissionError as error:
        result = str(error).split(":")[0]
    print(f"{label} | {result} | {desk.calls}")


for selected in (42, 99):
    for desk.delivery in (42, 99):
        for desk.key in (42, 99):
            run(f"{selected} {desk.delivery} {desk.key}", desk.open, selected)
desk.key = None
run("reassigned", desk.forward, 42)
run("redirect", desk.redirect, 42)
run("merged", desk.open, 42)
desk.delivery = None
run("upstream", desk.open, 99)
run("fresh", desk.open, 42)
