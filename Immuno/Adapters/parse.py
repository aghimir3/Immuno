"""Immuno Python adapter. Parse the supplied UTF-8 text without importing it."""
import ast
import json
import sys


def annotation(node):
    if node is None:
        return ""
    raw = node.value if isinstance(node, ast.Constant) and isinstance(node.value, str) else ast.unparse(node)
    return raw.replace(" ", "").replace("typing.", "").replace("builtins.", "")


def target(node):
    if isinstance(node, ast.Name):
        return node.id
    if isinstance(node, ast.Attribute) and isinstance(node.value, ast.Name) and node.value.id == "self":
        return "self." + node.attr
    return ""


def tables(nodes):
    result = {}
    for node in nodes:
        if isinstance(node, ast.AnnAssign) and annotation(node.annotation) in {"dict[int,str]", "Dict[int,str]"}:
            name = target(node.target)
            if name:
                result[name] = True
    return result


def analyze(item, runtime):
    path, code = item["path"], item["code"]
    tree = ast.parse(code, filename=path)
    lines = code.split("\n")
    starts = [0]
    for line in lines:
        starts.append(starts[-1] + len(line) + 1)
    edits = {}
    notes, features = [], []

    def offset(row, column):
        return starts[row - 1] + len(lines[row - 1].encode("utf8")[:column].decode("utf8"))

    def add(where, text, first=False):
        previous = edits.get(where, "")
        edits[where] = text + previous if first else previous + text

    def wrap(node, left, right):
        add(offset(node.lineno, node.col_offset), left)
        add(offset(node.end_lineno, node.end_col_offset), right, first=True)

    def visit(fn, outer, methods):
        loc = f"{fn.name} at line {fn.lineno}"
        result = annotation(fn.returns)
        if result not in {"str", "str|None", "Optional[str]", "list[str]", "List[str]"}:
            notes.append(loc + " (unsupported or missing return annotation)")
            return
        args = fn.args.posonlyargs + fn.args.args
        if methods:
            if not args or args[0].arg != "self":
                notes.append(loc + " (unsupported receiver)")
                return
            args = args[1:]
        inner = [node for stmt in fn.body for node in ast.walk(stmt)]
        if (isinstance(fn, ast.AsyncFunctionDef) or fn.decorator_list or fn.args.vararg or fn.args.kwarg
                or fn.args.kwonlyargs or any(isinstance(x, (ast.Lambda, ast.ClassDef, ast.FunctionDef,
                    ast.AsyncFunctionDef, ast.Yield, ast.YieldFrom)) for x in inner)):
            notes.append(loc + " (async, decorated, generator or nested scope)")
            return
        event = None
        if args and annotation(args[-1].annotation) in {"threading.Event", "Event"}:
            event = args[-1].arg
            args = args[:-1]
        if len(fn.args.defaults) > int(event is not None):
            notes.append(loc + " (optional data arguments)")
            return
        types = [annotation(a.annotation) for a in args]
        vector = types in [["list[str]"], ["List[str]"]] and result in {"list[str]", "List[str]"}
        keyed = types == ["int"] and result in {"str", "str|None", "Optional[str]"}
        plain = types in [["str"], ["str", "str"]] and result == "str"
        if not (keyed or plain or vector):
            notes.append(loc + " (ambiguous or unsupported input contract)")
            return
        mappings = dict(outer)
        mappings.update(tables(inner))
        lookups = []
        files = []
        for n in inner:
            if isinstance(n, ast.Subscript) and isinstance(n.ctx, ast.Load) and target(n.value) in mappings:
                lookups.append(n.value)
            if isinstance(n, ast.Call):
                if isinstance(n.func, ast.Attribute) and n.func.attr == "get" and target(n.func.value) in mappings:
                    lookups.append(n.func.value)
                if isinstance(n.func, ast.Name) and n.func.id == "open":
                    files.append(n)
                elif isinstance(n.func, ast.Attribute) and n.func.attr in {"read_text", "read_bytes", "open"}:
                    value = n.func.value
                    if (isinstance(value, ast.Call) and target(value.func) in {"Path"} or
                            isinstance(value, ast.Name) and value.id in {"io", "builtins"}):
                        files.append(n)
        if keyed and not lookups:
            notes.append(loc + " (no direct annotated dictionary read)")
            return
        for receiver in lookups:
            wrap(receiver, "_immuno_scope().store(", ")")
        for call in files:
            wrap(call, "(_immuno_scope().deny_file() or ", ")")
        selected = args[0].arg if keyed else None
        record = args[0].arg if vector else None
        add(starts[fn.lineno - 1], lines[fn.lineno - 1][:fn.col_offset] +
            f"@_immuno_protect(selected={selected!r}, vector={record!r}, cancelled={event!r})\n")
        kind = "selector" if keyed else "snapshot" if vector else "text"
        features.append(f"{loc} [{kind}, {len(lookups)} store, {len(files)} file, cancellation {bool(event)}]")

    module_tables = tables(tree.body)
    for entry in tree.body:
        if isinstance(entry, (ast.FunctionDef, ast.AsyncFunctionDef)):
            visit(entry, module_tables, False)
        elif isinstance(entry, ast.ClassDef):
            fields = dict(module_tables)
            fields.update({"self." + k: True for k in tables(entry.body)})
            for init in entry.body:
                if isinstance(init, ast.FunctionDef) and init.name == "__init__":
                    fields.update({k:v for k,v in tables(ast.walk(init)).items() if k.startswith("self.")})
            for fn in entry.body:
                if isinstance(fn, (ast.FunctionDef, ast.AsyncFunctionDef)) and not fn.name.startswith("__"):
                    visit(fn, fields, True)
    if features:
        if "_immuno_" in code or "_ImmunoScope" in code or "_ImmunoStore" in code:
            raise ValueError("reserved helper name collision")
        first = next(n for n in tree.body if isinstance(n, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)))
        start = min([first.lineno] + [d.lineno for d in first.decorator_list])
        add(starts[start - 1], runtime.rstrip() + "\n\n\n", first=True)
    chunks, inserts = [], []
    cursor = unit = 0
    for place, text in sorted(edits.items()):
        segment = code[cursor:place]
        unit += len(segment.encode("utf-16-le")) // 2
        chunks.extend([segment, text])
        inserts.append({"at": unit, "text": text})
        cursor = place
    chunks.append(code[cursor:])
    compile("".join(chunks), path, "exec", dont_inherit=True)
    return {"path": path, "notes": notes, "features": features, "inserts": inserts}


if __name__ == "__main__":
    request = json.load(sys.stdin)
    results = []
    for item in request["files"]:
        try:
            results.append(analyze(item, request["runtime"]))
        except Exception as error:
            print(f"{item['path']} ({type(error).__name__}, line {getattr(error, 'lineno', '?')}). No writes.", file=sys.stderr)
            sys.exit(2)
    json.dump(results, sys.stdout, ensure_ascii=True)
