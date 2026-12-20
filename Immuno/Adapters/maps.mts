// Both grammars run in a private directory. No application code or build scripts run.
import { readFileSync } from "node:fs";
import TS from "./tree-sitter.cjs";

type Node = InstanceType<typeof TS.Node>;
type Input = { path: string; code: string; key: string };
type Insert = { at: number; text: string };
type MapTypes = Map<string, string>;

const { files, language } = JSON.parse(readFileSync(0, "utf8"));
const java = language === "Java";
await TS.Parser.init();
const parser = new TS.Parser();
parser.setLanguage(await TS.Language.load(java ? "tree-sitter-java.wasm" : "tree-sitter-rust.wasm"));

const field = (n: Node, name: string) => n.childForFieldName(name);
const text = (n: Node | null) => n?.text.replace(/\s+/g, "") ?? "";
const children = (n: Node) => n.namedChildren.filter((x: Node | null) => x && !x.isExtra) as Node[];
const find = (n: Node, types: string[]) => n.descendantsOfType(types).filter(Boolean) as Node[];
const nameOf = (n: Node) => text(field(n, "name"));
const typeOf = (n: Node) => text(field(n, "type"));
const javaIds = new Map([["int", "Integer"], ["Integer", "Integer"], ["long", "Long"], ["Long", "Long"]]);
const rustId = /^(u|i)(8|16|32|64|128|size)$/;

function mapKey(type: string, ids = false): string | undefined {
  const match = java
    ? /^(?:java\.util\.)?(?:Map|HashMap|LinkedHashMap|TreeMap)<(Integer|Long),(\w+)>$/.exec(type)
    : /^(?:&)?(?:std::collections::)?(?:HashMap|BTreeMap)<([ui](?:8|16|32|64|128|size)),(\w+)>$/.exec(type);
  return match && match[2] === (ids ? match[1] : "String") ? match[1] : undefined;
}

// Bind fields only to their own class or a unique same-module Rust struct.
function fieldsOf(fn: Node, ids = false): MapTypes {
  const maps: MapTypes = new Map();
  const owner = fn.parent?.parent;
  if (!owner) return maps;
  if (java && owner.type === "class_declaration") {
    for (const decl of children(fn.parent!).filter(n => n.type === "field_declaration")) {
      const key = mapKey(typeOf(decl), ids);
      if (!key) continue;
      for (const v of children(decl).filter(n => n.type === "variable_declarator")) {
        maps.set(nameOf(v), key);
        maps.set("this." + nameOf(v), key);
      }
    }
  } else if (!java && owner.type === "impl_item" && owner.parent && !field(owner, "trait")) {
    const matches = children(owner.parent).filter(n => n.type === "struct_item" && nameOf(n) === typeOf(owner));
    if (matches.length !== 1) return maps;
    const body = field(matches[0], "body");
    if (body) for (const f of children(body).filter(n => n.type === "field_declaration")) {
      const key = mapKey(typeOf(f), ids);
      if (key) maps.set("self." + nameOf(f), key);
    }
  }
  return maps;
}

// The first statement must compute one ID from a typed field on this object.
// A literal key or default never authorizes a switch away from the input.
function resolution(fn: Node, get: Node, id: string, keyType: string) {
  const statements = children(field(fn, "body")!);
  const first = statements[0];
  if (statements.length !== 2 ||
      first.type !== (java ? "local_variable_declaration" : "let_declaration")) return;
  const decls = java ? children(first).filter(n => n.type === "variable_declarator") : [first];
  if (decls.length !== 1) return;
  const local = field(decls[0], java ? "name" : "pattern");
  const init = field(decls[0], "value");
  if (local?.type !== "identifier" || local.text === id || !init) return;
  const receiver = text(java ? field(get, "object") : field(field(get, "function")!, "value"));
  if (fieldsOf(fn, true).get(receiver) !== keyType) return;
  let args = children(field(get, "arguments")!);
  if (java) {
    if (get.id !== init.id || nameOf(get) !== "getOrDefault" || args.length !== 2) return;
  } else {
    if (args.length !== 1 || args[0].type !== "reference_expression" || init.type !== "call_expression") return;
    const key = field(args[0], "value");
    const defaults = children(field(init, "arguments")!);
    if (!key || defaults.length !== 1 ||
        text(init) !== receiver + ".get(&" + text(key) + ").copied().unwrap_or(" + text(defaults[0]) + ")") return;
    args = [key, defaults[0]];
  }
  if (!args.every(n => text(n) === id || /^(?:decimal_integer_literal|integer_literal)$/.test(n.type))) return;
  const choice = local.text;
  return args.every(n => text(n) === id)
    ? {choice, expected: choice, detail: ", resolved via " + receiver}
    : {choice, expected: id, detail: ", strict original"};
}

function analyze({code, path, key}: Input) {
  const notes: string[] = [], features: string[] = [], inserts: Insert[] = [];
  const prefix = java ? "Immuno" + key : "__immuno_" + key.toLowerCase();
  const insert = (at: number, value: string) => inserts.push({at, text: value});
  const surround = (n: Node, left: string, right: string) => {
    insert(n.startIndex, left);
    insert(n.endIndex, right);
  };
  const tree = parser.parse(code);
  if (!tree || tree.rootNode.hasError || tree.rootNode.endIndex !== code.length)
    throw new Error("invalid or unsupported syntax");
  const readers = new Set<number>();
  const callers: { fn: Node; resolved?: ReturnType<typeof resolution> }[] = [];

  function visit(fn: Node) {
    const body = field(fn, "body");
    if (!body) return;
    const site = nameOf(fn) + " at line " + (fn.startPosition.row + 1);
    const skip = (why: string) => notes.push(site + " (" + why + ")");
    const calls = find(body, [java ? "method_invocation" : "call_expression"]).filter(call => {
      if (java) return ["get", "getOrDefault"].includes(nameOf(call)) && children(field(call, "arguments")!).length > 0;
      const op = field(call, "function");
      return op?.type === "field_expression" && text(field(op, "field")) === "get";
    });
    if (!calls.length) { callers.push({fn}); return; }
    const result = text(field(fn, java ? "type" : "return_type"));
    const option = /^Option<(?:&?String|&str)>$/.test(result);
    if (java ? result !== "String" || fn.parent?.type !== "class_body"
             : !option && !/^Result<(?:&?String|&str),String>$/.test(result))
      return skip("unsupported return type");
    const nested = java ? ["lambda_expression","class_body","class_declaration","method_declaration"]
                        : ["async_block","function_item","try_block","unsafe_block","macro_invocation","attribute_item"];
    if (field(fn, "type_parameters") || find(body, nested).length ||
        (!java && (children(fn).some(n => n.type === "function_modifiers") ||
          !["source_file","declaration_list"].includes(fn.parent?.type ?? "") || code.includes("#![no_std]"))))
      return skip("nested or complex control flow");

    const maps = fieldsOf(fn);
    let selector = "", keyType = "";
    for (const param of children(field(fn, "parameters")!)) {
      if (!java && param.type === "self_parameter") continue;
      if (param.type !== (java ? "formal_parameter" : "parameter"))
        return skip("unsupported parameters");
      const id = field(param, java ? "name" : "pattern");
      if (id?.type !== "identifier") return skip("complex parameter");
      const type = typeOf(param);
      const map = mapKey(type);
      const numeric = java ? javaIds.get(type) : rustId.test(type) ? type : undefined;
      maps.delete(id.text);
      if (map) maps.set(id.text, map);
      else if (numeric && !selector) { selector = id.text; keyType = numeric; }
      else return skip("no unique numeric selector");
    }
    if (!selector) return skip("no numeric selector");
    if (calls.length === 1) {
      const resolved = resolution(fn, calls[0], selector, keyType);
      if (resolved) {
        callers.push({fn, resolved});
        return;
      }
    }
    for (const decl of find(body, java ? ["variable_declarator","catch_formal_parameter","enhanced_for_statement"]
                                       : ["let_declaration","for_expression","match_pattern"])) {
      const binding = field(decl, java ? "name" : "pattern") ?? decl;
      if (maps.has(text(binding)) || find(binding, ["identifier"]).some(n => maps.has(n.text)))
        return skip("shadowed map");
    }

    const lookups: Node[] = [];
    for (const call of calls) {
      // A return in a Rust closure exits only the closure. Never insert a guard there.
      for (let ancestor = call.parent; ancestor && ancestor.id !== body.id; ancestor = ancestor.parent)
        if (ancestor.type === "closure_expression") return skip("lookup inside closure");
      const receiver = java ? field(call, "object") : field(field(call, "function")!, "value");
      const args = children(field(call, "arguments")!);
      if (!receiver || maps.get(text(receiver)) !== keyType ||
          args.length !== (java && nameOf(call) === "getOrDefault" ? 2 : 1) ||
          (!java && args[0].type !== "reference_expression"))
        return skip("unknown map, key type or indirect lookup");
      lookups.push(args[0]);
    }
    if (code.includes(prefix) || java && code.includes("guard" + key)) throw new Error("generated identifier collision");
    // In Java the stop survives a catch block. A guarded return cannot publish a fallback.
    const indent = " ".repeat(Math.min(fn.startPosition.column, 64) + 4);
    const add = (lines: string[]) => insert(body.startIndex + 1, "\n" + indent + lines.join("\n" + indent) +
      (code[body.startIndex + 1] === "\n" ? "" : "\n" + indent));
    if (java) {
      const guard = "guard" + key;
      add([
        "// Immuno:managed:v1",
        "final class " + prefix + " {",
        "    private final java.lang." + keyType + " selected;",
        "    private boolean stopped;",
        "    " + prefix + "(java.lang." + keyType + " value) { selected = value; }",
        "    java.lang.Object key(java.lang.Object actual) {",
        "        if (stopped || selected == null || !selected.equals(actual)) {",
        "            stopped = true;",
        '            throw new java.lang.SecurityException("IMMUNO101");',
        "        }",
        "        return actual;",
        "    }",
        "    String release(String value) {",
        '        if (stopped) throw new java.lang.SecurityException("IMMUNO102");',
        "        return value;",
        "    }",
        "}",
        "final " + prefix + " " + guard + " = new " + prefix + "(" + selector + ");"
      ]);
      for (const lookup of lookups) surround(lookup, guard + ".key(", ")");
      for (const ret of find(body, ["return_statement"])) {
        const value = children(ret)[0];
        if (value) surround(value, guard + ".release(", ")");
      }
    } else {
      // An early return exits the enclosing function before .get or a fallback can run.
      add(["// Immuno:managed:v1", "let " + prefix + " = " + selector + ";"]);
      const failure = option ? "::core::option::Option::None" :
        '::core::result::Result::Err(::std::string::String::from("IMMUNO101"))';
      const actual = prefix + "_key";
      for (const lookup of lookups)
        surround(lookup, "match ", " {\n" + indent + "    " + actual + " if *" + actual + " == " + prefix +
          " => " + actual + ",\n" + indent + "    _ => return " + failure + ",\n" + indent + "}");
    }
    features.push(site + " [selector, " + lookups.length + " map lookup(s)]");
    readers.add(fn.id);
  }

  // A same-object fallback immediately forwarded to a known, guarded lookup.
  // Wrap just the expression that chooses the ID. Evaluate it exactly once.
  function handoff(fn: Node, resolved: ReturnType<typeof resolution>) {
    const owner = fn.parent?.parent;
    if (!owner || owner.type !== (java ? "class_declaration" : "impl_item") ||
        field(fn, "type_parameters") || field(owner, "trait") ||
        children(fn).some(n => n.type === "function_modifiers")) return;
    const statements = children(field(fn, "body")!);
    if (statements.length < 1 || statements.length > 2) return;
    const last = statements.at(-1)!;
    const call = java && last.type === "return_statement" ? children(last)[0] : last;
    if (call?.type !== (java ? "method_invocation" : "call_expression")) return;
    const op = field(call, "function");
    if (java ? !["", "this"].includes(text(field(call, "object"))) :
        op?.type !== "field_expression" || text(field(op, "value")) !== "self") return;
    const name = java ? nameOf(call) : text(field(op!, "field"));
    const matches = children(fn.parent!).filter(n => n.type === fn.type && nameOf(n) === name);
    if (matches.length !== 1 || !readers.has(matches[0].id)) return;
    const worker = matches[0];
    const result = text(field(fn, java ? "type" : "return_type"));
    if (text(field(worker, java ? "type" : "return_type")) !== result) return;
    function input(method: Node) {
      const args = children(field(method, "parameters")!);
      if (java && children(method).some(n => n.type === "modifiers" && /\bstatic\b/.test(n.text))) return;
      if (!java && args.shift()?.type !== "self_parameter") return;
      if (args.length !== 1 || args[0].type !== (java ? "formal_parameter" : "parameter")) return;
      const param = field(args[0], java ? "name" : "pattern");
      if (param?.type === "identifier") return { name: param.text, type: typeOf(args[0]) };
    }
    const a = input(fn), b = input(worker);
    if (!a || !b || a.name !== b.name || a.type !== b.type) return;
    const skip = () => {
      if (!resolved) notes.push(nameOf(fn) + " at line " + (fn.startPosition.row + 1) + " (unsupported handoff)");
    };
    const args = children(field(call, "arguments")!);
    if (args.length !== 1) return skip();
    let value = args[0];
    const choice = resolved?.choice ?? a.name, expected = resolved?.expected ?? a.name;
    if (statements.length === 2 && !resolved) {
      const set = children(statements[0])[0];
      if (statements[0].type !== "expression_statement" || set?.type !== "assignment_expression" ||
          !set.children.some(n => n?.type === "=") || text(field(set, "left")) !== a.name ||
          text(value) !== a.name) return skip();
      value = field(set, "right")!;
    }
    const indent = " ".repeat(Math.min(fn.startPosition.column, 64));
    if (java) {
      if (value.type !== "ternary_expression") return skip();
      const choices = [field(value, "consequence")!, field(value, "alternative")!];
      if (!choices.some(n => text(n) === choice) || !choices.some(n =>
          text(n) !== choice && (n.type === "identifier" ||
            n.type === "field_access" && text(field(n, "object")) === "this"))) return skip();
      if (resolved && (text(choices[0]) !== choice || text(choices[1]) === a.name ||
          text(field(value, "condition")) !== text(choices[1]) + "==null")) return skip();
      const helper = prefix + "Handoff" + fn.startIndex;
      const differs = ["int","long"].includes(a.type) ? "selected != delivered" :
        "selected == null || !selected.equals(delivered)";
      insert(fn.endIndex, "\n\n" + indent + "private " + a.type + " " + helper +
        "(" + a.type + " selected, " + a.type + " delivered) {\n" +
        indent + '    if (' + differs + ') throw new java.lang.SecurityException("IMMUNO107");\n' +
        indent + "    return delivered;\n" + indent + "}");
      surround(value, helper + "(" + expected + ", ", ")");
    } else {
      if (value.type !== "call_expression") return skip();
      const fallback = field(value, "function")!;
      const source = field(fallback, "value");
      if (fallback.type !== "field_expression" || text(field(fallback, "field")) !== "unwrap_or" ||
          source?.type !== "field_expression" || text(field(source, "value")) !== "self" ||
          text(field(value, "arguments")) !== "(" + choice + ")") return skip();
      const actual = prefix + "_delivered";
      const failure = result.startsWith("Option<") ? "::core::option::Option::None" :
        '::core::result::Result::Err(::std::string::String::from("IMMUNO107"))';
      surround(value, "match ", " {\n" + indent + "        " + actual + " if " + actual + " == " +
        expected + " => " + actual + ",\n" + indent + "        _ => return " + failure + ",\n" + indent + "    }");
    }
    features.push(nameOf(fn) + " at line " + (fn.startPosition.row + 1) +
      " [handoff " + a.name + " -> " + name + "(" + a.name + "), " +
      (result.startsWith("Option<") ? "None" : "IMMUNO107") + (resolved?.detail ?? "") + "]");
    return true;
  }

  try {
    for (const fn of find(tree.rootNode, [java ? "method_declaration" : "function_item"])) visit(fn);
    for (const {fn, resolved} of callers) {
      if (readers.size && handoff(fn, resolved)) continue;
      if (resolved) notes.push(nameOf(fn) + " at line " + (fn.startPosition.row + 1) +
        " (ID lookup without a supported handoff)");
    }
    inserts.sort((a,b) => a.at - b.at);
    if (inserts.length) {
      const parts: string[] = [];
      let cursor = 0;
      for (const edit of inserts) { parts.push(code.slice(cursor, edit.at), edit.text); cursor = edit.at; }
      parts.push(code.slice(cursor));
      const check = parser.parse(parts.join(""));
      if (!check || check.rootNode.hasError) throw new Error("generated syntax cannot be parsed");
      check.delete();
    }
    return {path, notes, features, inserts};
  } finally { tree.delete(); }
}

const results = [];
for (const file of files) {
  try { results.push(analyze(file)); }
  catch (error) {
    console.error(file.path + " could not be transformed: " + (error as Error).message + ". No writes.");
    process.exitCode = 2;
    break;
  }
}
parser.delete();
if (!process.exitCode) process.stdout.write(JSON.stringify(results));
