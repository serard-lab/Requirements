// Makes TypeScript sources follow their design, for rac design patch: renames a type or a member with TypeScript's own
// language service, so that every use follows, and gives a field the type that the design writes.
//
// node rename.mjs <request.json> <output.json>
//
// The request names the folders whose .ts files form one program, the source of each package that they import by name,
// and the changes, in order:
//   { "folders": ["Contracts.TypeScript/packages", ...],
//     "packages": { "@rac-local/contracts": "Contracts.TypeScript/packages/contracts/src/index.ts", ... },
//     "changes": [ { "kind": "retype", "file": "...", "type": "RequestPayment", "member": "attempt", "to": "string" },
//                  { "kind": "rename", "file": "...", "type": "RequestPayment", "member": "attempt", "name": "tryCount" },
//                  { "kind": "rename", "file": "...", "type": "RequestPayment", "member": null, "name": "PaymentRequest",
//                    "from": "request-payment", "module": "payment-request" } ] }
// Each change finds its declaration by the names that the code has when the change is made, never by a position: a
// change before it may have moved the text. A renamed member of a class takes its constructor parameter of the same
// name along. A renamed type whose file is named after it moves to the file of its new name, with every import of it.
// The output lists each file whose text changed, from the folder where node runs, and the changes that were refused.
// Nothing is written but the output: rac writes the files once the patch is reviewed.

import fs from "node:fs";
import path from "node:path";
import ts from "typescript";

// The version of what this script reads and writes, which TypeScriptPatcher.Version must be.
const VERSION = "1.0.0";

function main(args) {
  if (args.length !== 2) {
    console.error("usage: node rename.mjs <request.json> <output.json>");
    return 2;
  }
  const [input, output] = args;
  const request = JSON.parse(fs.readFileSync(input, "utf8"));
  const files = new Map();
  for (const folder of request.folders) walk(folder, files);
  const original = new Map(files);
  const moved = new Map();
  const refused = [];

  const versions = new Map([...files.keys()].map((file) => [file, 0]));
  const host = {
    getScriptFileNames: () => [...files.keys()],
    getScriptVersion: (file) => String(versions.get(normal(file)) ?? 0),
    getScriptSnapshot: (file) => {
      const text = files.get(normal(file)) ?? (fs.existsSync(file) ? fs.readFileSync(file, "utf8") : undefined);
      return text === undefined ? undefined : ts.ScriptSnapshot.fromString(text);
    },
    getCurrentDirectory: () => process.cwd(),
    getCompilationSettings: () => ({
      target: ts.ScriptTarget.ESNext,
      module: ts.ModuleKind.ESNext,
      moduleResolution: ts.ModuleResolutionKind.Bundler,
      allowImportingTsExtensions: true,
      noEmit: true,
      strict: true,
      baseUrl: ".",
      paths: Object.fromEntries(Object.entries(request.packages).map(([name, source]) => [name, [source]])),
    }),
    getDefaultLibFileName: (options) => ts.getDefaultLibFilePath(options),
    fileExists: (file) => files.has(normal(file)) || fs.existsSync(file),
    readFile: (file) => files.get(normal(file)) ?? (fs.existsSync(file) ? fs.readFileSync(file, "utf8") : undefined),
    readDirectory: ts.sys.readDirectory,
    directoryExists: ts.sys.directoryExists,
    getDirectories: ts.sys.getDirectories,
  };
  const service = ts.createLanguageService(host, ts.createDocumentRegistry());
  const preferences = { providePrefixAndSuffixTextForRename: true, importModuleSpecifierEnding: "ts" };

  function update(file, text) {
    files.set(file, text);
    versions.set(file, (versions.get(file) ?? 0) + 1);
  }

  // Applies text changes, file by file, from the end of each file so that the earlier spans stay where they are.
  function apply(edits) {
    for (const [file, changes] of edits) {
      let text = files.get(file);
      for (const change of [...changes].sort((a, b) => b.start - a.start)) text = text.slice(0, change.start) + change.text + text.slice(change.start + change.length);
      update(file, text);
    }
  }

  function renameAt(file, position, name, edits) {
    const locations = service.findRenameLocations(file, position, false, false, preferences);
    if (!locations) return false;
    for (const location of locations) {
      const target = normal(location.fileName);
      if (!files.has(target)) continue;
      const list = edits.get(target) ?? [];
      if (!list.some((each) => each.start === location.textSpan.start)) list.push({ start: location.textSpan.start, length: location.textSpan.length, text: (location.prefixText ?? "") + name + (location.suffixText ?? "") });
      edits.set(target, list);
    }
    return true;
  }

  for (const change of request.changes) {
    const file = moved.get(normal(change.file)) ?? normal(change.file);
    const shown = `${change.type}${change.member ? "." + change.member : ""}`;
    const source = files.has(file) ? ts.createSourceFile(file, files.get(file), ts.ScriptTarget.Latest, true, ts.ScriptKind.TS) : null;
    const declarations = source ? source.statements.filter((statement) => named(statement) === change.type) : [];
    if (declarations.length === 0) {
      refused.push(`${shown}: ${change.file} declares no ${change.type}.`);
      continue;
    }
    if (change.kind === "rename" && !change.member) {
      // A type, with every declaration of its name: the constant and the type of an enumeration are one.
      const edits = new Map();
      for (const declaration of declarations) renameAt(file, nameOf(declaration).getStart(source), change.name, edits);
      apply(edits);
      if (change.module && path.posix.basename(file, ".ts") === change.from) {
        const target = path.posix.join(path.posix.dirname(file), `${change.module}.ts`);
        if (files.has(target)) refused.push(`${shown}: ${target} exists already, so ${file} keeps its name.`);
        else {
          const imports = new Map();
          for (const edit of service.getEditsForFileRename(file, target, {}, preferences))
            if (files.has(normal(edit.fileName))) imports.set(normal(edit.fileName), edit.textChanges.map((each) => ({ start: each.span.start, length: each.span.length, text: each.newText })));
          apply(imports);
          update(target, files.get(file));
          files.delete(file);
          moved.set(normal(change.file), target);
        }
      }
      continue;
    }
    const owner = declarations.find((declaration) => ts.isClassDeclaration(declaration) || ts.isInterfaceDeclaration(declaration));
    const members = owner ? owner.members.filter((member) => member.name && ts.isIdentifier(member.name) && member.name.text === change.member) : [];
    const constructor = owner && ts.isClassDeclaration(owner) ? owner.members.find(ts.isConstructorDeclaration) : undefined;
    const parameter = constructor?.parameters.find((each) => ts.isIdentifier(each.name) && each.name.text === change.member);
    if (members.length === 0 && !parameter) {
      refused.push(`${shown}: ${change.type} has no member ${change.member} in ${change.file}.`);
      continue;
    }
    if (change.kind === "retype") {
      const nodes = [...members, ...(parameter ? [parameter] : [])].filter((node) => node.type);
      if (nodes.length === 0) {
        refused.push(`${shown}: its type is not written, so there is nothing to replace.`);
        continue;
      }
      apply(new Map([[file, nodes.map((node) => ({ start: node.type.getStart(source), length: node.type.getEnd() - node.type.getStart(source), text: change.to }))]]));
      continue;
    }
    // A member, then the parameter of the constructor that sets it, unless it is the member itself.
    const edits = new Map();
    for (const member of members) renameAt(file, member.name.getStart(source), change.name, edits);
    if (parameter && !members.includes(parameter)) renameAt(file, parameter.name.getStart(source), change.name, edits);
    apply(edits);
  }

  const changed = [];
  for (const [file, text] of files) {
    const from = [...moved.entries()].find(([, to]) => to === file)?.[0] ?? file;
    if (original.get(from) !== text || from !== file) changed.push({ path: from, newPath: file, text });
  }
  fs.writeFileSync(output, JSON.stringify({ patcher: VERSION, files: changed, refused }) + "\n", "utf8");
  return 0;
}

function walk(folder, files) {
  if (!fs.existsSync(folder)) return;
  for (const entry of fs.readdirSync(folder, { withFileTypes: true })) {
    const full = path.join(folder, entry.name);
    if (entry.isDirectory()) {
      if (entry.name !== "node_modules" && entry.name !== "dist") walk(full, files);
    } else if (entry.name.endsWith(".ts") && !entry.name.endsWith(".d.ts")) files.set(normal(full), fs.readFileSync(full, "utf8"));
  }
}

function normal(file) {
  return path.relative(".", path.resolve(file)).split(path.sep).join("/");
}

function named(statement) {
  if (ts.isVariableStatement(statement)) {
    const [first] = statement.declarationList.declarations;
    return first && ts.isIdentifier(first.name) ? first.name.text : undefined;
  }
  return statement.name && ts.isIdentifier(statement.name) ? statement.name.text : undefined;
}

function nameOf(statement) {
  return ts.isVariableStatement(statement) ? statement.declarationList.declarations[0].name : statement.name;
}

process.exitCode = main(process.argv.slice(2));
