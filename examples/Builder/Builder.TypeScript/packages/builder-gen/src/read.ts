import ts from "typescript-api";

/** How a builder makes its object, as BuilderAttribute.instantiation says. */
export type Instantiation =
  | { kind: "init" }
  | { kind: "ctor" }
  | { kind: "factory"; method: string }
  | { kind: "custom" };

/** What a property of a target holds. */
export type Shape =
  | { kind: "value" }
  | { kind: "list"; item: string }
  | { kind: "map"; key: string; value: string };

/** A property that the builder sets: a public field of the target that is neither static nor readonly. */
export interface Property {
  readonly name: string;
  /** The type without undefined, as the source writes it, such as string[]. */
  readonly type: string;
  readonly optional: boolean;
  readonly shape: Shape;
}

/** A class that a @builder tag marks. */
export interface Target {
  readonly name: string;
  readonly instantiation: Instantiation;
  /** The class of the errors of a typed builder. */
  readonly exception: string | undefined;
  readonly properties: readonly Property[];
}

/** An import that the generated file needs, as the source declares or imports the name. */
export interface Imported {
  readonly name: string;
  /** The module, relative to the source file, or undefined for the source file itself. */
  readonly module: string | undefined;
  /** The name that the module exports, when the source renames it. */
  readonly exported: string | undefined;
  readonly typeOnly: boolean;
}

/** The targets of a source file, and the names that their types use. */
export interface Source {
  readonly targets: readonly Target[];
  /** The names that the source declares or imports, which the generated file may import from it. */
  readonly names: ReadonlyMap<string, Imported>;
}

/** Reads the classes of a source file that a @builder tag marks. */
export const read = (fileName: string, text: string): Source => {
  const file = ts.createSourceFile(
    fileName,
    text,
    ts.ScriptTarget.Latest,
    true,
    ts.ScriptKind.TS,
  );
  const targets: Target[] = [];
  const names = new Map<string, Imported>();
  for (const statement of file.statements) {
    if (ts.isImportDeclaration(statement)) {
      importedNames(statement, names);
      continue;
    }
    const declared = declaredName(statement);
    if (declared !== undefined && exported(statement)) {
      names.set(declared.name, {
        name: declared.name,
        module: undefined,
        exported: undefined,
        typeOnly: declared.typeOnly,
      });
    }
    if (ts.isClassDeclaration(statement)) {
      const tag = ts
        .getJSDocTags(statement)
        .find((found) => found.tagName.text === "builder");
      if (tag !== undefined) targets.push(target(statement, tag, fileName));
    }
  }
  return { targets, names };
};

const target = (
  node: ts.ClassDeclaration,
  tag: ts.JSDocTag,
  fileName: string,
): Target => {
  const name = node.name?.text;
  if (name === undefined)
    throw new Error(
      `${fileName}: a class without a name cannot have a builder.`,
    );
  if (!exported(node))
    throw new Error(`${fileName}: ${name} must be exported to have a builder.`);
  if ((node.typeParameters?.length ?? 0) > 0) {
    throw new Error(
      `${fileName}: ${name} is generic; builder-gen writes builders of plain classes only.`,
    );
  }
  const options = new Map(
    [
      ...(ts.getTextOfJSDocComment(tag.comment) ?? "").matchAll(/(\w+)=(\S+)/g),
    ].map((match) => [match[1] ?? "", match[2] ?? ""] as const),
  );
  for (const key of options.keys()) {
    if (key !== "instantiation" && key !== "exception") {
      throw new Error(
        `${fileName}: ${name} has an unknown @builder option ${key}.`,
      );
    }
  }
  return {
    name,
    instantiation: instantiation(
      options.get("instantiation") ?? "init",
      `${fileName}: ${name}`,
    ),
    exception: options.get("exception"),
    properties: node.members.flatMap((member) => {
      const found = property(member);
      return found === undefined ? [] : [found];
    }),
  };
};

const instantiation = (text: string, where: string): Instantiation => {
  if (text === "init" || text === "ctor" || text === "custom")
    return { kind: text };
  if (text.startsWith("factory:") && text.length > "factory:".length) {
    return { kind: "factory", method: text.slice("factory:".length) };
  }
  throw new Error(`${where} has an unknown instantiation ${text}.`);
};

const property = (member: ts.ClassElement): Property | undefined => {
  if (!ts.isPropertyDeclaration(member) || !ts.isIdentifier(member.name))
    return undefined;
  const modifiers = ts.getModifiers(member) ?? [];
  const skipped = [
    ts.SyntaxKind.StaticKeyword,
    ts.SyntaxKind.ReadonlyKeyword,
    ts.SyntaxKind.PrivateKeyword,
    ts.SyntaxKind.ProtectedKeyword,
    ts.SyntaxKind.DeclareKeyword,
  ];
  if (modifiers.some((modifier) => skipped.includes(modifier.kind)))
    return undefined;
  if (member.type === undefined) {
    throw new Error(
      `${member.name.text} needs a type for builder-gen to read.`,
    );
  }
  const type = defined(member.type);
  return {
    name: member.name.text,
    type: type.getText(),
    optional: member.questionToken !== undefined || type !== member.type,
    shape: shape(type),
  };
};

/** The type without undefined and null, such as string for string | undefined. */
const defined = (type: ts.TypeNode): ts.TypeNode => {
  if (!ts.isUnionTypeNode(type)) return type;
  const kept = type.types.filter(
    (member) =>
      member.kind !== ts.SyntaxKind.UndefinedKeyword &&
      !(
        ts.isLiteralTypeNode(member) &&
        member.literal.kind === ts.SyntaxKind.NullKeyword
      ),
  );
  return kept.length === 1 && kept[0] !== undefined ? kept[0] : type;
};

const shape = (type: ts.TypeNode): Shape => {
  if (ts.isArrayTypeNode(type))
    return { kind: "list", item: type.elementType.getText() };
  if (ts.isTypeReferenceNode(type) && ts.isIdentifier(type.typeName)) {
    const [first, second] = type.typeArguments ?? [];
    if (type.typeName.text === "Array" && first !== undefined)
      return { kind: "list", item: first.getText() };
    if (
      type.typeName.text === "Map" &&
      first !== undefined &&
      second !== undefined
    ) {
      return { kind: "map", key: first.getText(), value: second.getText() };
    }
  }
  return { kind: "value" };
};

const exported = (node: ts.Statement): boolean =>
  ts.canHaveModifiers(node) &&
  (ts.getModifiers(node) ?? []).some(
    (modifier) => modifier.kind === ts.SyntaxKind.ExportKeyword,
  );

const declaredName = (
  node: ts.Statement,
): { name: string; typeOnly: boolean } | undefined => {
  if (ts.isClassDeclaration(node) && node.name !== undefined)
    return { name: node.name.text, typeOnly: false };
  if (ts.isInterfaceDeclaration(node) || ts.isTypeAliasDeclaration(node)) {
    return { name: node.name.text, typeOnly: true };
  }
  return undefined;
};

const importedNames = (
  node: ts.ImportDeclaration,
  names: Map<string, Imported>,
): void => {
  const clause = node.importClause;
  const bindings = clause?.namedBindings;
  if (
    clause === undefined ||
    bindings === undefined ||
    !ts.isNamedImports(bindings)
  )
    return;
  if (!ts.isStringLiteral(node.moduleSpecifier)) return;
  const module = node.moduleSpecifier.text;
  for (const element of bindings.elements) {
    names.set(element.name.text, {
      name: element.name.text,
      module,
      exported: element.propertyName?.getText(),
      typeOnly: clause.isTypeOnly || element.isTypeOnly,
    });
  }
};

/** The names that a type mentions, such as OrderLine and Map for Map<string, OrderLine>. */
export const mentioned = (type: string): string[] => {
  const file = ts.createSourceFile(
    "type.ts",
    `type T = ${type};`,
    ts.ScriptTarget.Latest,
    true,
  );
  const found: string[] = [];
  const visit = (node: ts.Node): void => {
    if (ts.isTypeReferenceNode(node)) {
      let name: ts.EntityName = node.typeName;
      while (ts.isQualifiedName(name)) name = name.left;
      found.push(name.text);
    }
    ts.forEachChild(node, visit);
  };
  visit(file);
  return found;
};
