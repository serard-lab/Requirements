// Writes the declarations of the TypeScript sources under folders as JSON, for rac design inspect.
//
// node declarations.mjs <output.json> <folder>...
//
// Each .ts file is parsed by the parser of the typescript package that package-lock.json pins: nothing is type-checked,
// emitted, imported or run. A file with a syntax error has the first one, at its line and column, and no declarations.
// Lines and columns count from 1, and those of a named declaration are those of its name. Types are written as
// TypeScript's printer writes them, on one line, such as readonly string[] or (value: T) => void.

import fs from "node:fs";
import path from "node:path";
import ts from "typescript";

// The version of what this script writes, which TypeScriptReader.Version must be.
const VERSION = "1.0.0";

const printer = ts.createPrinter({ removeComments: true, newLine: ts.NewLineKind.LineFeed, omitTrailingSemicolon: true });

function main(args) {
  if (args.length < 2) {
    console.error("usage: node declarations.mjs <output.json> <folder>...");
    return 2;
  }
  const [output, ...folders] = args;
  const paths = [];
  for (const folder of folders) walk(folder, paths);
  paths.sort((a, b) => (a < b ? -1 : a > b ? 1 : 0));
  const files = paths.map(read);
  fs.writeFileSync(output, JSON.stringify({ reader: VERSION, files }) + "\n", "utf8");
  return 0;
}

function walk(folder, paths) {
  if (!fs.existsSync(folder)) return;
  for (const entry of fs.readdirSync(folder, { withFileTypes: true })) {
    const full = path.join(folder, entry.name);
    if (entry.isDirectory()) walk(full, paths);
    else if (entry.name.endsWith(".ts") && !entry.name.endsWith(".d.ts")) paths.push(path.relative(".", full).split(path.sep).join("/"));
  }
}

function read(file) {
  let text;
  try {
    text = fs.readFileSync(file, "utf8");
  } catch (error) {
    return { path: file, error: `It cannot be read: ${error.message}` };
  }
  const source = ts.createSourceFile(file, text, ts.ScriptTarget.Latest, true, ts.ScriptKind.TS);
  const problems = source.parseDiagnostics ?? [];
  if (problems.length > 0) {
    const first = problems[0];
    const at = source.getLineAndCharacterOfPosition(first.start ?? 0);
    return { path: file, error: `(${at.line + 1},${at.character + 1}): ${ts.flattenDiagnosticMessageText(first.messageText, " ")}` };
  }
  const reader = new Reader(source);
  return { path: file, error: null, items: source.statements.flatMap((statement) => reader.statement(statement)) };
}

class Reader {
  constructor(source) {
    this.source = source;
  }

  place(node) {
    const at = this.source.getLineAndCharacterOfPosition((node.name ?? node).getStart(this.source));
    return { line: at.line + 1, column: at.character + 1 };
  }

  type(node) {
    return node ? printer.printNode(ts.EmitHint.Unspecified, node, this.source) : null;
  }

  expression(node) {
    return node ? printer.printNode(ts.EmitHint.Expression, node, this.source) : null;
  }

  name(node) {
    if (!node) return "";
    if (ts.isIdentifier(node) || ts.isPrivateIdentifier(node)) return node.text;
    if (ts.isStringLiteral(node) || ts.isNumericLiteral(node)) return node.text;
    return `[${this.expression(node.expression ?? node)}]`;
  }

  modifiers(node) {
    return (ts.getModifiers(node) ?? []).map((modifier) => ts.tokenToString(modifier.kind));
  }

  // The text of the last /** */ comment before a node, without its stars.
  doc(node) {
    const ranges = ts.getLeadingCommentRanges(this.source.text, node.getFullStart()) ?? [];
    const comment = ranges.filter((range) => this.source.text.startsWith("/**", range.pos)).at(-1);
    if (!comment) return null;
    const body = this.source.text.slice(comment.pos + 3, comment.end - 2);
    return body.split("\n").map((line) => line.replace(/^\s*\* ?/, "").trim()).filter((line) => line.length > 0).join("\n");
  }

  generics(node) {
    return (node.typeParameters ?? []).map((parameter) => this.type(parameter));
  }

  parameters(node) {
    return (node.parameters ?? []).map((parameter) => ({
      name: this.name(parameter.name),
      ...this.place(parameter),
      type: this.type(parameter.type),
      optional: parameter.questionToken !== undefined,
      rest: parameter.dotDotDotToken !== undefined,
      default: this.expression(parameter.initializer),
      modifiers: this.modifiers(parameter),
    }));
  }

  heritage(node, token) {
    const clause = (node.heritageClauses ?? []).find((each) => each.token === token);
    return clause ? clause.types.map((each) => this.type(each)) : [];
  }

  statement(node) {
    const exported = this.modifiers(node).includes("export");
    const common = (kind, name) => ({ kind, name, ...this.place(node), exported, modifiers: this.modifiers(node) });
    if (ts.isImportDeclaration(node)) {
      const clause = node.importClause;
      const bindings = clause?.namedBindings;
      return [{
        kind: "import",
        name: node.moduleSpecifier.text,
        ...this.place(node),
        typeOnly: clause?.isTypeOnly ?? false,
        default: clause?.name?.text ?? null,
        namespace: bindings && ts.isNamespaceImport(bindings) ? bindings.name.text : null,
        names: bindings && ts.isNamedImports(bindings) ? bindings.elements.map((element) => this.specifier(element)) : [],
      }];
    }
    if (ts.isExportDeclaration(node)) {
      const clause = node.exportClause;
      return [{
        kind: "export",
        name: node.moduleSpecifier?.text ?? null,
        ...this.place(node),
        typeOnly: node.isTypeOnly,
        namespace: clause && ts.isNamespaceExport(clause) ? clause.name.text : null,
        names: clause && ts.isNamedExports(clause) ? clause.elements.map((element) => this.specifier(element)) : clause ? [] : ["*"],
      }];
    }
    if (ts.isClassDeclaration(node)) {
      return [{
        ...common("class", node.name?.text ?? "default"),
        doc: this.doc(node),
        generics: this.generics(node),
        extends: this.heritage(node, ts.SyntaxKind.ExtendsKeyword),
        implements: this.heritage(node, ts.SyntaxKind.ImplementsKeyword),
        members: node.members.map((member) => this.member(member)),
      }];
    }
    if (ts.isInterfaceDeclaration(node)) {
      return [{
        ...common("interface", node.name.text),
        doc: this.doc(node),
        generics: this.generics(node),
        extends: this.heritage(node, ts.SyntaxKind.ExtendsKeyword),
        members: node.members.map((member) => this.member(member)),
      }];
    }
    if (ts.isTypeAliasDeclaration(node)) {
      return [{ ...common("type", node.name.text), doc: this.doc(node), generics: this.generics(node), type: this.type(node.type) }];
    }
    if (ts.isEnumDeclaration(node)) {
      return [{
        ...common("enum", node.name.text),
        members: node.members.map((member) => ({ name: this.name(member.name), ...this.place(member), value: this.expression(member.initializer) })),
      }];
    }
    if (ts.isFunctionDeclaration(node)) {
      return [{ ...common("function", node.name?.text ?? "default"), ...this.signature(node) }];
    }
    if (ts.isVariableStatement(node)) {
      const constant = (node.declarationList.flags & ts.NodeFlags.Const) !== 0;
      return node.declarationList.declarations.map((declaration) => {
        let value = declaration.initializer;
        const asConst = value !== undefined && ts.isAsExpression(value) && ts.isTypeReferenceNode(value.type) && value.type.typeName.getText(this.source) === "const";
        if (asConst) value = value.expression;
        return {
          kind: "variable",
          name: this.name(declaration.name),
          ...this.place(declaration),
          exported,
          modifiers: this.modifiers(node),
          constant,
          asConst,
          type: this.type(declaration.type),
          value: value && !ts.isObjectLiteralExpression(value) ? this.expression(value) : null,
          entries: value && ts.isObjectLiteralExpression(value)
            ? value.properties.map((property) => ({
              name: this.name(property.name),
              ...this.place(property),
              value: ts.isPropertyAssignment(property) ? this.expression(property.initializer) : null,
            }))
            : null,
        };
      });
    }
    if (ts.isModuleDeclaration(node)) return [{ ...common("namespace", this.name(node.name)) }];
    return [{ kind: "other", name: ts.SyntaxKind[node.kind], ...this.place(node), exported, modifiers: this.modifiers(node) }];
  }

  specifier(element) {
    const name = element.propertyName ? `${this.name(element.propertyName)} as ${element.name.text}` : element.name.text;
    return element.isTypeOnly ? `type ${name}` : name;
  }

  signature(node) {
    return {
      doc: this.doc(node),
      async: this.modifiers(node).includes("async"),
      generics: this.generics(node),
      parameters: this.parameters(node),
      returns: this.type(node.type),
      body: node.body !== undefined,
    };
  }

  member(node) {
    const head = (kind) => ({ kind, name: this.name(node.name), ...this.place(node), modifiers: this.modifiers(node) });
    if (ts.isPropertyDeclaration(node) || ts.isPropertySignature(node)) {
      return { ...head("property"), doc: this.doc(node), optional: node.questionToken !== undefined, type: this.type(node.type), value: this.expression(node.initializer) };
    }
    if (ts.isConstructorDeclaration(node)) return { ...head("constructor"), name: "constructor", ...this.signature(node) };
    if (ts.isMethodDeclaration(node) || ts.isMethodSignature(node)) return { ...head("method"), optional: node.questionToken !== undefined, ...this.signature(node) };
    if (ts.isGetAccessorDeclaration(node)) return { ...head("get"), ...this.signature(node) };
    if (ts.isSetAccessorDeclaration(node)) return { ...head("set"), ...this.signature(node) };
    return { kind: "other", name: ts.SyntaxKind[node.kind], ...this.place(node), modifiers: this.modifiers(node) };
  }
}

process.exitCode = main(process.argv.slice(2));
