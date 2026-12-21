// Makes Python sources follow their design, for rac design patch: renames a member with the rename of pyright's language
// server, so that every use follows, keyword arguments and uses through a type annotation included, and gives a field
// the annotation that the design writes.
//
// node rename.mjs <request.json> <output.json>
//
// The request names the folders whose .py files form the program, the source folders that imports find packages in,
// the language server, and the changes, in order:
//   { "folders": ["Contracts.Python/packages", ...],
//     "sources": ["Contracts.Python/packages/contracts/src", ...],
//     "server": ".rac/patch-tools/python/node_modules/pyright/langserver.index.js",
//     "changes": [ { "kind": "retype", "file": "...", "type": "RequestPayment", "member": "attempt", "to": "str" },
//                  { "kind": "rename", "file": "...", "type": "RequestPayment", "member": "attempt", "name": "try_count" } ] }
// Each change finds its declaration by the names that the code has when the change is made, never by a position: a
// change before it may have moved the text. A member is found as its files write it: a field, a case of an enumeration
// in capitals, a method or a property, protected with a leading underscore, which the new name keeps.
// The output lists each file whose text changed, from the folder where node runs, and the changes that were refused.
// Nothing is written but the output, and pyrightconfig.json while the server runs: rac writes the files once the patch
// is reviewed.

import { spawn } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

// The version of what this script reads and writes, which PythonReader.PatcherVersion must be.
const VERSION = "1.0.0";

// How long the server may take over everything.
const TIMEOUT = 300_000;

async function main(args) {
  if (args.length !== 2) {
    console.error("usage: node rename.mjs <request.json> <output.json>");
    return 2;
  }
  const [input, output] = args;
  const request = JSON.parse(fs.readFileSync(input, "utf8"));
  const files = new Map();
  for (const folder of request.folders) walk(folder, files);
  const original = new Map(files);
  const refused = [];

  // Imports find each package in its source folder, as uv's editable installs do.
  const config = path.resolve("pyrightconfig.json");
  if (fs.existsSync(config)) throw new Error(`${config} exists already, and the patch would replace it.`);
  fs.writeFileSync(config, JSON.stringify({ extraPaths: request.sources }) + "\n", "utf8");
  const server = new Server(request.server);
  try {
    await server.request("initialize", {
      processId: process.pid,
      rootUri: pathToFileURL(path.resolve(".")).href,
      workspaceFolders: [{ uri: pathToFileURL(path.resolve(".")).href, name: "workspace" }],
      capabilities: { workspace: { workspaceEdit: { documentChanges: true }, configuration: true } },
    });
    server.notify("initialized", {});
    const versions = new Map();
    for (const [file, text] of files) {
      versions.set(file, 1);
      server.notify("textDocument/didOpen", { textDocument: { uri: uri(file), languageId: "python", version: 1, text } });
    }
    function update(file, text) {
      files.set(file, text);
      versions.set(file, versions.get(file) + 1);
      server.notify("textDocument/didChange", { textDocument: { uri: uri(file), version: versions.get(file) }, contentChanges: [{ text }] });
    }

    for (const change of request.changes) {
      const file = normal(change.file);
      const shown = `${change.type}.${change.member}`;
      if (!files.has(file)) {
        refused.push(`${shown}: ${change.file} is not a file of the workspaces.`);
        continue;
      }
      const found = member(files.get(file), change.type, change.member);
      if (!found) {
        refused.push(`${shown}: ${change.type} has no member ${change.member} in ${change.file}.`);
        continue;
      }
      if (change.kind === "retype") {
        if (!found.annotation) {
          refused.push(`${shown}: its type is not written, so there is nothing to replace.`);
          continue;
        }
        const text = files.get(file);
        update(file, text.slice(0, found.annotation.start) + change.to + text.slice(found.annotation.end));
        continue;
      }
      const name = (found.name.startsWith("_") ? "_" : "") + (found.upper ? change.name.toUpperCase() : change.name);
      const answer = await server.request("textDocument/rename", { textDocument: { uri: uri(file) }, position: found.position, newName: name });
      const edits = new Map();
      for (const document of answer?.documentChanges ?? []) {
        if (!document.textDocument) throw new Error(`pyright answers the rename of ${shown} with a change of files, which RaC does not make.`);
        edits.set(fromUri(document.textDocument.uri), document.edits);
      }
      for (const [each, list] of Object.entries(answer?.changes ?? {})) edits.set(fromUri(each), list);
      if (edits.size === 0) {
        refused.push(`${shown}: pyright renames nothing there.`);
        continue;
      }
      for (const [target, list] of edits) {
        if (!files.has(target)) throw new Error(`pyright renames ${shown} in ${target}, which is not a file of the workspaces.`);
        let text = files.get(target);
        const spans = list.map((edit) => ({ start: offset(text, edit.range.start), end: offset(text, edit.range.end), text: edit.newText }));
        for (const span of spans.sort((a, b) => b.start - a.start)) text = text.slice(0, span.start) + span.text + text.slice(span.end);
        update(target, text);
      }
    }
  } finally {
    await server.close();
    fs.rmSync(config, { force: true });
  }

  const changed = [...files].filter(([file, text]) => original.get(file) !== text).map(([file, text]) => ({ path: file, newPath: file, text }));
  fs.writeFileSync(output, JSON.stringify({ patcher: VERSION, files: changed, refused }) + "\n", "utf8");
  return 0;
}

// The declaration of a member of a class: where its name is, and the span of its annotation when it has one.
function member(text, type, name) {
  const lines = text.split("\n");
  const starts = [];
  for (let at = 0, index = 0; index < lines.length; at += lines[index].length + 1, index++) starts.push(at);
  const heading = lines.findIndex((line) => new RegExp(`^(\\s*)class\\s+${escape(type)}\\b`).test(line));
  if (heading < 0) return null;
  const outer = indentOf(lines[heading]);
  let inner = null;
  for (let index = heading + 1; index < lines.length; index++) {
    const line = lines[index].replace(/\r$/, "");
    if (line.trim() === "") continue;
    const indent = indentOf(line);
    if (indent <= outer) break;
    inner ??= indent;
    if (indent !== inner) continue;
    const body = line.slice(indent);
    const names = [name, `_${name}`, name.toUpperCase()];
    const field = /^([A-Za-z_][A-Za-z0-9_]*)\s*(?::\s*([^=]*?)\s*)?(?:=.*)?$/.exec(body);
    const method = /^(?:async\s+)?def\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(.*?\)\s*(?:->\s*(.*?)\s*)?:\s*$/.exec(body);
    const match = method ?? field;
    if (!match || !names.includes(match[1])) continue;
    const column = indent + body.indexOf(match[1], method ? body.indexOf("def") + 3 : 0);
    let annotation = null;
    if (match[2]) {
      const from = body.lastIndexOf(match[2]);
      annotation = { start: starts[index] + indent + from, end: starts[index] + indent + from + match[2].length };
    }
    return { name: match[1], upper: match[1] === name.toUpperCase() && match[1] !== name, position: { line: index, character: column }, annotation };
  }
  return null;
}

// The offset of an LSP position: a line from 0, and a character from 0 in UTF-16 code units, as JavaScript counts them.
function offset(text, position) {
  let at = 0;
  for (let line = 0; line < position.line; line++) {
    const end = text.indexOf("\n", at);
    if (end < 0) return text.length;
    at = end + 1;
  }
  return Math.min(at + position.character, text.length);
}

function indentOf(line) {
  return line.length - line.trimStart().length;
}

function escape(name) {
  return name.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

class Server {
  constructor(script) {
    this.process = spawn(process.execPath, [script, "--stdio"], { stdio: ["pipe", "pipe", "inherit"] });
    this.buffer = Buffer.alloc(0);
    this.next = 0;
    this.pending = new Map();
    this.timer = setTimeout(() => this.fail(new Error(`pyright did not finish within ${TIMEOUT / 1000} seconds.`)), TIMEOUT);
    this.process.on("exit", (code) => this.fail(new Error(`pyright ended with ${code}.`)));
    this.process.stdout.on("data", (chunk) => {
      this.buffer = Buffer.concat([this.buffer, chunk]);
      for (;;) {
        const head = this.buffer.indexOf("\r\n\r\n");
        if (head < 0) return;
        const length = Number(/Content-Length: (\d+)/i.exec(this.buffer.subarray(0, head).toString())[1]);
        if (this.buffer.length < head + 4 + length) return;
        const message = JSON.parse(this.buffer.subarray(head + 4, head + 4 + length).toString("utf8"));
        this.buffer = this.buffer.subarray(head + 4 + length);
        if (message.id !== undefined && message.method) {
          // The server asks: no setting is given, and anything else is accepted.
          this.send({ jsonrpc: "2.0", id: message.id, result: message.method === "workspace/configuration" ? message.params.items.map(() => null) : null });
        } else if (message.id !== undefined && this.pending.has(message.id)) {
          const { resolve, reject, method } = this.pending.get(message.id);
          this.pending.delete(message.id);
          if (message.error) reject(new Error(`pyright refuses ${method}: ${message.error.message}`));
          else resolve(message.result);
        }
      }
    });
  }

  send(message) {
    const text = Buffer.from(JSON.stringify(message), "utf8");
    this.process.stdin.write(`Content-Length: ${text.length}\r\n\r\n`);
    this.process.stdin.write(text);
  }

  request(method, params) {
    return new Promise((resolve, reject) => {
      const id = ++this.next;
      this.pending.set(id, { resolve, reject, method });
      this.send({ jsonrpc: "2.0", id, method, params });
    });
  }

  notify(method, params) {
    this.send({ jsonrpc: "2.0", method, params });
  }

  fail(error) {
    for (const { reject } of this.pending.values()) reject(error);
    this.pending.clear();
  }

  async close() {
    clearTimeout(this.timer);
    if (this.process.exitCode !== null) return;
    this.process.removeAllListeners("exit");
    const ended = new Promise((resolve) => this.process.on("exit", resolve));
    try {
      await Promise.race([this.request("shutdown", null), new Promise((resolve) => setTimeout(resolve, 5000))]);
      this.notify("exit", null);
    } catch {
      // A server that cannot shut down is stopped below.
    }
    await Promise.race([ended, new Promise((resolve) => setTimeout(resolve, 5000))]);
    if (this.process.exitCode === null) this.process.kill();
  }
}

function walk(folder, files) {
  if (!fs.existsSync(folder)) return;
  for (const entry of fs.readdirSync(folder, { withFileTypes: true })) {
    const full = path.join(folder, entry.name);
    if (entry.isDirectory()) {
      if (![".venv", "__pycache__", "node_modules", "dist", "build"].includes(entry.name)) walk(full, files);
    } else if (entry.name.endsWith(".py") || entry.name.endsWith(".pyi")) files.set(normal(full), fs.readFileSync(full, "utf8"));
  }
}

function normal(file) {
  return path.relative(".", path.resolve(file)).split(path.sep).join("/");
}

function uri(file) {
  return pathToFileURL(path.resolve(file)).href;
}

function fromUri(each) {
  return normal(fileURLToPath(each));
}

main(process.argv.slice(2)).then((code) => (process.exitCode = code), (error) => {
  console.error(error.message);
  process.exitCode = 1;
});
