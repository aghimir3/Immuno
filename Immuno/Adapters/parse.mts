// Invoked by Immuno with a private copy of the pinned TypeScript compiler.
import ts from "./compiler.cjs";
import { readFileSync } from "node:fs";
import type * as TS from "typescript";

type Input = { path: string; code: string; key: string };
type FunctionNode = TS.MethodDeclaration | TS.FunctionDeclaration | TS.ArrowFunction;

function analyze(item: Input, runtime: string) {
  const { code, path, key } = item;
  const parse = (source: string) => {
    // The pinned compiler exposes parse diagnostics outside the public SourceFile type.
    const file = ts.createSourceFile(path, source, ts.ScriptTarget.Latest, true) as
      TS.SourceFile & { readonly parseDiagnostics: readonly TS.Diagnostic[] };
    if (file.parseDiagnostics.length) throw new Error("TypeScript syntax cannot be parsed");
    return file as TS.SourceFile;
  };
  const tree = parse(code);
  const changes = new Map<number,string>();
  const notes: string[] = [];
  const features: string[] = [];
  const readers = new Set<TS.MethodDeclaration>();
  const callers: TS.MethodDeclaration[] = [];
  const globalMaps = new Set<string>();
  const fileCalls = new Set<string>();
  const fsObjects = new Set<string>();
  const prefix = "_immuno" + key;
  const local = prefix + "Guard";
  const text = (node?: TS.Node) => node?.getText(tree).replace(/\s+/g,"") ?? "";
  const kind = ts.SyntaxKind;

  function insert(where: number, value: string, first = false) {
    const previous = changes.get(where) ?? "";
    changes.set(where, first ? value + previous : previous + value);
  }
  function wrap(node: TS.Node, left: string, right: string) {
    insert(node.getStart(tree),left);
    insert(node.getEnd(),right,true);
  }
  function mapType(n: TS.VariableDeclaration | TS.PropertyDeclaration, valueType = "string") {
    const init = n.initializer;
    const pair = "number," + valueType;
    if (["Map<" + pair + ">", "ReadonlyMap<" + pair + ">"].includes(text(n.type))) return true;
    return init && ts.isNewExpression(init) && text(init.expression) === "Map" &&
      init.typeArguments?.map(text).join(",") === pair;
  }
  for (const n of tree.statements) {
    if (ts.isVariableStatement(n))
      for (const d of n.declarationList.declarations)
        if (ts.isIdentifier(d.name) && mapType(d)) globalMaps.add(d.name.text);
    if (ts.isImportDeclaration(n) && ["node:fs","fs"].includes((n.moduleSpecifier as TS.StringLiteral).text)) {
      if (n.importClause?.name) fsObjects.add(n.importClause.name.text);
      const bindings = n.importClause?.namedBindings;
      if (bindings && ts.isNamespaceImport(bindings)) fsObjects.add(bindings.name.text);
      if (bindings && ts.isNamedImports(bindings))
        for (const part of bindings.elements)
          if (["readFileSync","openSync","createReadStream"].includes((part.propertyName ?? part.name).text))
            fileCalls.add(part.name.text);
    }
  }

  function visit(fn: FunctionNode, name: string, fields: Set<string>) {
    if (!fn.body) return;
    const loc = name + " at line " + (tree.getLineAndCharacterOfPosition(fn.getStart(tree)).line + 1);
    const skip = (why: string) => { notes.push(loc + " (" + why + ")"); };
    const result = text(fn.type);
    const args = [...fn.parameters];
    const signal = text(args.at(-1)?.type) === "AbortSignal" ? args.pop() : undefined;
    if (fn.typeParameters || fn.asteriskToken || fn.modifiers?.some(m => m.kind === kind.AsyncKeyword ||
        m.kind === kind.Decorator) || fn.parameters.some(p=>!ts.isIdentifier(p.name)) ||
        args.some(p=>p.dotDotDotToken || p.questionToken || p.initializer))
      return skip("async, decorated or complex signature");
    const types = args.map(p=>text(p.type));
    const vector = types.length === 1 && ["string[]","Array<string>"].includes(types[0]) && result === types[0];
    const plain = types.length >= 1 && types.length <= 2 && types.every(t=>t==="string") && result === "string";
    const keyed = types.length === 1 && types[0]==="number" &&
      ["string","string|undefined","undefined|string"].includes(result);
    if (!plain && !keyed && !vector) return skip("ambiguous or unsupported typed signature");
    const mappings = new Set([...globalMaps, ...fields]);
    const stores: TS.Expression[] = [], files: TS.CallExpression[] = [];
    let nested = false;
    function find(n: TS.Node) {
      if (ts.isFunctionLike(n) || ts.isClassDeclaration(n)) { nested = true; return; }
      if (ts.isVariableDeclaration(n) && ts.isIdentifier(n.name) && mapType(n)) mappings.add(n.name.text);
      if (ts.isCallExpression(n)) {
        const callee = n.expression;
        if (ts.isPropertyAccessExpression(callee)) {
          const receiver = text(callee.expression);
          if (mappings.has(receiver) && ["get","has"].includes(callee.name.text))
            stores.push(callee.expression);
          if (fsObjects.has(receiver) && ["readFileSync","openSync","createReadStream"].includes(callee.name.text))
            files.push(n);
        } else if (ts.isIdentifier(callee) && fileCalls.has(callee.text)) files.push(n);
      }
      ts.forEachChild(n,find);
    }
    find(fn.body);
    if (nested) return skip("nested function scope");
    if (keyed && !signal && ts.isMethodDeclaration(fn) && ts.isClassDeclaration(fn.parent) &&
        !fn.modifiers?.some(m => m.kind === kind.StaticKeyword)) {
      if (stores.length) readers.add(fn);
      else if (!files.length) { callers.push(fn); return; }
    }
    if (keyed && !stores.length) return skip("no direct typed Map read");
    const first = text(args[0].name);
    const selected = keyed ? first : "undefined";
    const cancelled = signal ? text(signal.name) : "undefined";
    const pre = "\n  const " + local + " = " + prefix + "Begin(" + selected + ", " + cancelled + ");\n  try {\n" +
      (vector ? "    " + first + " = " + local + ".copy(" + first + ");\n" : "") +
      "    const " + prefix + "Body = (): " + result + " => ";
    const post = ";\n    return " + local + ".release(" + prefix + "Body()" +
      (vector ? ".slice()" : "") + ");\n  } finally { " + local + ".close(); }\n";
    const block = ts.isBlock(fn.body);
    insert(block ? fn.body.getStart(tree)+1 : fn.body.getStart(tree), (block ? "" : "{") + pre + (block ? "{" : "("));
    for (const expr of stores) wrap(expr,local + ".map(",")");
    for (const expr of files) wrap(expr,"(" + local + ".file(), ",")");
    insert(block ? fn.body.getEnd()-1 : fn.body.getEnd(),(block ? "}" : ")") + post + (block ? "" : "}"));
    features.push(loc + " [" + (keyed ? "selector" : vector ? "snapshot" : "text") +
      ", " + stores.length + " store, " + files.length + " file, cancellation " + Boolean(signal) + "]");
  }

  for (const item of tree.statements) {
    if (ts.isFunctionDeclaration(item) && item.name) visit(item,item.name.text,new Set());
    if (ts.isVariableStatement(item)) for (const d of item.declarationList.declarations)
      if (ts.isIdentifier(d.name) && d.initializer && ts.isArrowFunction(d.initializer))
        visit(d.initializer,d.name.text,new Set());
    if (ts.isClassDeclaration(item)) {
      const fields = new Set<string>();
      for (const member of item.members)
        if (ts.isPropertyDeclaration(member) && mapType(member)) fields.add("this."+text(member.name));
      for (const member of item.members)
        if (ts.isMethodDeclaration(member)) visit(member,text(member.name),fields);
    }
  }
  // Use a local ID already computed by this invocation. Never emit a second get().
  function resolution(owner: TS.ClassDeclaration, stmt: TS.VariableStatement, id: string) {
    const list = stmt.declarationList;
    if (!(list.flags & ts.NodeFlags.Const) || list.declarations.length !== 1) return;
    const decl = list.declarations[0], expr = decl.initializer;
    if (!ts.isIdentifier(decl.name) || text(decl.name) === id || !expr || !ts.isBinaryExpression(expr) ||
        expr.operatorToken.kind !== kind.QuestionQuestionToken || !ts.isCallExpression(expr.left)) return;
    const get = expr.left.expression;
    if (!ts.isPropertyAccessExpression(get) || get.name.text !== "get" ||
        !ts.isPropertyAccessExpression(get.expression) || get.expression.expression.kind !== kind.ThisKeyword ||
        get.expression.questionDotToken || get.questionDotToken || expr.left.questionDotToken ||
        expr.left.arguments.length !== 1) return;
    const source = get.expression;
    const fields = owner.members.filter(m => text(m.name) === text(source.name));
    if (fields.length !== 1 || !ts.isPropertyDeclaration(fields[0]) || !mapType(fields[0], "number")) return;
    const args = [expr.left.arguments[0], expr.right];
    if (!args.every(n => text(n) === id || ts.isNumericLiteral(n))) return;
    const choice = text(decl.name);
    return args.every(n => text(n) === id)
      ? {choice, expected: choice, detail: ", resolved via " + text(source)}
      : {choice, expected: id, detail: ", strict original"};
  }

  // A supported handoff has one alternative to the expected ID, on this same object.
  function handoff(fn: TS.MethodDeclaration, id: string) {
    if (!ts.isClassDeclaration(fn.parent)) return;
    const body = fn.body!.statements;
    const last = body.at(-1);
    if (!last || body.length > 2 || !ts.isReturnStatement(last)) return;
    const call = last.expression;
    if (!call || !ts.isCallExpression(call) || call.questionDotToken || call.arguments.length !== 1 ||
        !ts.isPropertyAccessExpression(call.expression) || call.expression.questionDotToken ||
        call.expression.expression.kind !== kind.ThisKeyword) return;
    const name = text(call.expression.name);
    const matches = fn.parent.members.filter(m => text(m.name) === name);
    if (matches.length !== 1 || !ts.isMethodDeclaration(matches[0]) || !readers.has(matches[0]) ||
        text(matches[0].parameters[0].name) !== id) return;
    let value = call.arguments[0];
    let choice = id, expected = id, detail = "";
    if (body.length === 2 && ts.isVariableStatement(body[0])) {
      const resolved = resolution(fn.parent, body[0], id);
      if (!resolved) return;
      ({choice, expected, detail} = resolved);
    } else if (body.length === 2) {
      if (!ts.isExpressionStatement(body[0]) || text(value) !== id) return;
      const set = body[0].expression;
      if (!ts.isBinaryExpression(set) || set.operatorToken.kind !== kind.EqualsToken || text(set.left) !== id) return;
      value = set.right;
    }
    if (!ts.isBinaryExpression(value) || value.operatorToken.kind !== kind.QuestionQuestionToken ||
        text(value.right) !== choice || !ts.isPropertyAccessExpression(value.left) ||
        value.left.expression.kind !== kind.ThisKeyword) return;
    wrap(value, prefix + "Handoff(" + expected + ", ", ")");
    return name + "(" + id + "), IMMUNO107" + detail;
  }

  let used = false;
  for (const fn of callers) {
    const id = text(fn.parameters[0].name);
    const name = handoff(fn, id);
    const site = text(fn.name) + " at line " + (tree.getLineAndCharacterOfPosition(fn.getStart(tree)).line + 1);
    if (name) {
      used = true;
      features.push(site + " [handoff " + id + " -> " + name + "]");
    } else notes.push(site + " (no direct read or supported handoff)");
  }
  if (used) runtime += `
function _immunoHandoff(selected: number, delivered: number): number {
  if (typeof selected !== "number" || selected !== delivered) {
    for (let frame = _immunoCurrent; frame; frame = frame.parent) frame.stopped = true;
    throw new Error("IMMUNO107: ID changed before dispatch.");
  }
  return delivered;
}
`;
  if (features.length) {
    if (code.includes(prefix)) throw new Error("helper collision");
    const first = tree.statements.find(n => !ts.isImportDeclaration(n) &&
      !(ts.isExpressionStatement(n) && ts.isStringLiteral(n.expression)));
    if (!first) throw new Error("no safe insertion point");
    const header = runtime.replaceAll("_ImmunoState",prefix+"State").replaceAll("_immunoCurrent",prefix+"Current")
      .replaceAll("_immunoBegin",prefix+"Begin").replaceAll("_immunoHandoff",prefix+"Handoff").trimEnd();
    const position = first.getFullStart();
    const firstChar = code.startsWith("#!") ? code.indexOf("\n")+1 : 0;
    insert(Math.max(firstChar,position),"\n"+header+"\n\n",true);
  }

  const inserts = [...changes].sort((a,b)=>a[0]-b[0]).map(([at,text])=>({at,text}));
  const pieces: string[] = [];
  let cursor = 0;
  for (const change of inserts) { pieces.push(code.slice(cursor,change.at),change.text); cursor=change.at; }
  pieces.push(code.slice(cursor));
  parse(pieces.join(""));
  return {path, notes, features, inserts};
}

const request = JSON.parse(readFileSync(0,"utf8"));
const results = [];
for (const file of request.files) {
  try { results.push(analyze(file,request.runtime)); }
  catch { console.error(file.path+" could not be transformed. No writes."); process.exit(2); }
}
process.stdout.write(JSON.stringify(results));
