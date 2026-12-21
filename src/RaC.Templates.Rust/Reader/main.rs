//! Writes the declarations of the Rust sources under folders as JSON, for rac design inspect:
//! `rac-declarations <output.json> <folder>...`. Each file is parsed by syn, as the compiler's macros parse Rust: nothing
//! is compiled or run. A file that syn cannot parse has an error with its line and column, and no items.
//!
//! Lines count from 1, and columns from 1 in characters. Types are written as the source writes them, with the spacing
//! of rustfmt: `Vec<String>`, `&mut Self`, `Option<&'a str>`, `impl Fn(i32) -> bool`.

use std::fmt::Write as _;
use std::path::{Path, PathBuf};
use std::{env, fs, process};

use proc_macro2::{Delimiter, Spacing, Span, TokenStream, TokenTree};
use syn::spanned::Spanned;
use quote::ToTokens;
use syn::{Attribute, Fields, FnArg, GenericParam, Generics, ImplItem, Item, ReturnType, Signature, TraitItem, UseTree, Visibility};

/// The version of what this program writes, which RustReader.Version must be.
const VERSION: &str = "1.0.0";

fn main() {
    let arguments: Vec<String> = env::args().skip(1).collect();
    if arguments.len() < 2 {
        eprintln!("usage: rac-declarations <output.json> <folder>...");
        process::exit(2);
    }
    let mut files = Vec::new();
    for folder in &arguments[1..] {
        collect(Path::new(folder), &mut files);
    }
    files.sort();
    let mut out = String::new();
    write!(out, "{{\"reader\":{},\"files\":[", quoted(VERSION)).unwrap();
    for (index, file) in files.iter().enumerate() {
        if index > 0 {
            out.push(',');
        }
        out.push_str(&read_file(file));
    }
    out.push_str("]}\n");
    if let Err(error) = fs::write(&arguments[0], out) {
        eprintln!("rac-declarations cannot write {}: {error}", arguments[0]);
        process::exit(2);
    }
}

/// The .rs files of a folder and of its folders. A folder that does not exist has none.
fn collect(folder: &Path, files: &mut Vec<PathBuf>) {
    let Ok(entries) = fs::read_dir(folder) else { return };
    for entry in entries.flatten() {
        let path = entry.path();
        if path.is_dir() {
            collect(&path, files);
        } else if path.extension().is_some_and(|extension| extension == "rs") {
            files.push(path);
        }
    }
}

fn read_file(path: &Path) -> String {
    let shown = path.to_string_lossy().replace('\\', "/");
    let text = match fs::read_to_string(path) {
        Ok(text) => text,
        Err(error) => return format!("{{\"path\":{},\"error\":{}}}", quoted(&shown), quoted(&format!("It cannot be read: {error}"))),
    };
    match syn::parse_file(&text) {
        Ok(file) => {
            let items: Vec<String> = file.items.iter().map(item).collect();
            format!("{{\"path\":{},\"error\":null,\"items\":[{}]}}", quoted(&shown), items.join(","))
        }
        Err(error) => {
            let start = error.span().start();
            let message = format!("({},{}): {error}", start.line, start.column + 1);
            format!("{{\"path\":{},\"error\":{}}}", quoted(&shown), quoted(&message))
        }
    }
}

// ---- Items ----

fn item(item: &Item) -> String {
    match item {
        Item::Struct(declared) => {
            let (shape, fields) = fields(&declared.fields);
            format!(
                "{{\"kind\":\"struct\",\"name\":{},{},{},{},\"shape\":\"{shape}\",\"fields\":[{}]}}",
                quoted(&declared.ident.to_string()),
                place(declared.ident.span()),
                head(&declared.vis, &declared.attrs),
                generics(&declared.generics),
                fields.join(",")
            )
        }
        Item::Enum(declared) => {
            let variants: Vec<String> = declared
                .variants
                .iter()
                .map(|variant| {
                    let (shape, fields) = fields(&variant.fields);
                    format!(
                        "{{\"name\":{},{},\"doc\":{},\"shape\":\"{shape}\",\"fields\":[{}],\"value\":{}}}",
                        quoted(&variant.ident.to_string()),
                        place(variant.ident.span()),
                        optional(doc(&variant.attrs)),
                        fields.join(","),
                        optional(variant.discriminant.as_ref().map(|(_, value)| text(value)))
                    )
                })
                .collect();
            format!(
                "{{\"kind\":\"enum\",\"name\":{},{},{},{},\"variants\":[{}]}}",
                quoted(&declared.ident.to_string()),
                place(declared.ident.span()),
                head(&declared.vis, &declared.attrs),
                generics(&declared.generics),
                variants.join(",")
            )
        }
        Item::Trait(declared) => {
            let members: Vec<String> = declared
                .items
                .iter()
                .map(|member| match member {
                    TraitItem::Fn(function) => signature(&function.sig, &Visibility::Inherited, &function.attrs, function.default.is_some()),
                    TraitItem::Type(alias) => other("type", &alias.ident.to_string(), alias.ident.span(), &Visibility::Inherited),
                    TraitItem::Const(constant) => other("const", &constant.ident.to_string(), constant.ident.span(), &Visibility::Inherited),
                    member => other("item", &text(member), member.span(), &Visibility::Inherited),
                })
                .collect();
            let parents: Vec<String> = declared.supertraits.iter().map(|parent| quoted(&text(parent))).collect();
            format!(
                "{{\"kind\":\"trait\",\"name\":{},{},{},{},\"parents\":[{}],\"members\":[{}]}}",
                quoted(&declared.ident.to_string()),
                place(declared.ident.span()),
                head(&declared.vis, &declared.attrs),
                generics(&declared.generics),
                parents.join(","),
                members.join(",")
            )
        }
        Item::Impl(declared) => {
            let members: Vec<String> = declared
                .items
                .iter()
                .map(|member| match member {
                    ImplItem::Fn(function) => signature(&function.sig, &function.vis, &function.attrs, true),
                    ImplItem::Type(alias) => other("type", &alias.ident.to_string(), alias.ident.span(), &alias.vis),
                    ImplItem::Const(constant) => other("const", &constant.ident.to_string(), constant.ident.span(), &constant.vis),
                    member => other("item", &text(member), member.span(), &Visibility::Inherited),
                })
                .collect();
            let contract = declared
                .trait_
                .as_ref()
                .map(|(negative, path, _)| format!("{}{}", if negative.is_some() { "!" } else { "" }, text(path)));
            format!(
                "{{\"kind\":\"impl\",\"name\":{},{},\"public\":true,\"doc\":{},\"attributes\":[],{},\"trait\":{},\"members\":[{}]}}",
                quoted(&text(&declared.self_ty)),
                place(declared.self_ty.span()),
                optional(doc(&declared.attrs)),
                generics(&declared.generics),
                optional(contract),
                members.join(",")
            )
        }
        Item::Fn(function) => {
            let inner = signature(&function.sig, &function.vis, &function.attrs, true);
            format!("{{\"kind\":\"fn\",{}", &inner[1..])
        }
        Item::Mod(module) => format!(
            "{{\"kind\":\"mod\",\"name\":{},{},{},\"inline\":{}}}",
            quoted(&module.ident.to_string()),
            place(module.ident.span()),
            head(&module.vis, &module.attrs),
            module.content.is_some()
        ),
        Item::Use(import) => {
            let mut paths = Vec::new();
            uses(&import.tree, String::new(), &mut paths);
            let paths: Vec<String> = paths.iter().map(|path| quoted(path)).collect();
            format!(
                "{{\"kind\":\"use\",\"name\":{},{},{},\"paths\":[{}]}}",
                quoted(&text(&import.tree)),
                place(import.use_token.span),
                head(&import.vis, &import.attrs),
                paths.join(",")
            )
        }
        Item::Const(constant) => other("const", &constant.ident.to_string(), constant.ident.span(), &constant.vis),
        Item::Static(value) => other("static", &value.ident.to_string(), value.ident.span(), &value.vis),
        Item::Type(alias) => other("type", &alias.ident.to_string(), alias.ident.span(), &alias.vis),
        Item::Union(union) => other("union", &union.ident.to_string(), union.ident.span(), &union.vis),
        Item::Macro(call) => other("macro", &text(&call.mac.path), call.span(), &Visibility::Inherited),
        _ => other("item", "", item.span(), &Visibility::Inherited),
    }
}

/// Each path that a use declaration brings in, with what it is brought in as: `crate::a::B as C` gives `crate::a::B as C`.
fn uses(tree: &UseTree, prefix: String, paths: &mut Vec<String>) {
    match tree {
        UseTree::Path(path) => uses(&path.tree, format!("{prefix}{}::", path.ident), paths),
        UseTree::Name(name) => paths.push(format!("{prefix}{}", name.ident)),
        UseTree::Rename(rename) => paths.push(format!("{prefix}{} as {}", rename.ident, rename.rename)),
        UseTree::Glob(_) => paths.push(format!("{prefix}*")),
        UseTree::Group(group) => {
            for tree in &group.items {
                uses(tree, prefix.clone(), paths);
            }
        }
    }
}

/// The shape of fields, and each field. Those of a tuple are named by their position.
fn fields(fields: &Fields) -> (&'static str, Vec<String>) {
    let shape = match fields {
        Fields::Named(_) => "named",
        Fields::Unnamed(_) => "tuple",
        Fields::Unit => "unit",
    };
    let fields = fields
        .iter()
        .enumerate()
        .map(|(index, field)| {
            let (name, span) = match &field.ident {
                Some(ident) => (ident.to_string(), ident.span()),
                None => (index.to_string(), field.ty.span()),
            };
            format!(
                "{{\"name\":{},{},\"public\":{},\"type\":{},\"doc\":{}}}",
                quoted(&name),
                place(span),
                is_public(&field.vis),
                quoted(&text(&field.ty)),
                optional(doc(&field.attrs))
            )
        })
        .collect();
    (shape, fields)
}

/// A function: of a trait, an impl block or a module. It has no body when a trait requires it.
fn signature(signature: &Signature, visibility: &Visibility, attributes: &[Attribute], body: bool) -> String {
    let mut receiver = String::from("null");
    let mut parameters = Vec::new();
    for input in &signature.inputs {
        match input {
            FnArg::Receiver(given) => {
                receiver = quoted(&if given.colon_token.is_some() {
                    format!("self: {}", text(&given.ty))
                } else {
                    let reference = given.reference.as_ref().map_or(String::new(), |(_, lifetime)| match lifetime {
                        Some(lifetime) => format!("&{lifetime} "),
                        None => "&".to_owned(),
                    });
                    format!("{reference}{}self", if given.mutability.is_some() { "mut " } else { "" })
                })
            }
            FnArg::Typed(typed) => parameters.push(format!(
                "{{\"name\":{},{},\"type\":{}}}",
                quoted(&text(&typed.pat)),
                place(typed.pat.span()),
                quoted(&text(&typed.ty))
            )),
        }
    }
    let returns = match &signature.output {
        ReturnType::Default => None,
        ReturnType::Type(_, returned) => Some(text(returned)),
    };
    format!(
        "{{\"name\":{},{},{},{},\"async\":{},\"unsafe\":{},\"const\":{},\"receiver\":{receiver},\"parameters\":[{}],\"returns\":{},\"body\":{body}}}",
        quoted(&signature.ident.to_string()),
        place(signature.ident.span()),
        head(visibility, attributes),
        generics(&signature.generics),
        signature.asyncness.is_some(),
        signature.unsafety.is_some(),
        signature.constness.is_some(),
        parameters.join(","),
        optional(returns)
    )
}

/// A declaration that the reader names and locates only.
fn other(what: &str, name: &str, span: Span, visibility: &Visibility) -> String {
    format!(
        "{{\"kind\":\"other\",\"what\":{},\"name\":{},{},\"public\":{}}}",
        quoted(what),
        quoted(name),
        place(span),
        is_public(visibility)
    )
}

// ---- Parts ----

fn place(span: Span) -> String {
    let start = span.start();
    format!("\"line\":{},\"column\":{}", start.line, start.column + 1)
}

/// Whether the declaration is public, its documentation, and its other attributes.
fn head(visibility: &Visibility, attributes: &[Attribute]) -> String {
    let others: Vec<String> = attributes
        .iter()
        .filter(|attribute| !attribute.path().is_ident("doc"))
        .map(|attribute| quoted(&text(&attribute.meta)))
        .collect();
    format!(
        "\"public\":{},\"doc\":{},\"attributes\":[{}]",
        is_public(visibility),
        optional(doc(attributes)),
        others.join(",")
    )
}

/// Only pub is public: pub(crate) and pub(super) stay in the crate.
fn is_public(visibility: &Visibility) -> bool {
    matches!(visibility, Visibility::Public(_))
}

/// The parameters of a type or a function, as written, such as `T: Clone`, and its where clause.
fn generics(generics: &Generics) -> String {
    let parameters: Vec<String> = generics
        .params
        .iter()
        .map(|parameter| match parameter {
            GenericParam::Type(parameter) => quoted(&text(parameter)),
            GenericParam::Lifetime(parameter) => quoted(&text(parameter)),
            GenericParam::Const(parameter) => quoted(&text(parameter)),
        })
        .collect();
    format!(
        "\"generics\":[{}],\"where\":{}",
        parameters.join(","),
        optional(generics.where_clause.as_ref().map(|clause| text(clause)))
    )
}

/// The documentation comments, one line each, without the space after ///.
fn doc(attributes: &[Attribute]) -> Option<String> {
    let lines: Vec<String> = attributes
        .iter()
        .filter(|attribute| attribute.path().is_ident("doc"))
        .filter_map(|attribute| match &attribute.meta {
            syn::Meta::NameValue(pair) => match &pair.value {
                syn::Expr::Lit(syn::ExprLit { lit: syn::Lit::Str(value), .. }) => {
                    let value = value.value();
                    Some(value.strip_prefix(' ').map(str::to_owned).unwrap_or(value))
                }
                _ => None,
            },
            _ => None,
        })
        .collect();
    if lines.is_empty() { None } else { Some(lines.join("\n")) }
}

// ---- Text ----

/// The tokens of a node, with the spacing of rustfmt.
fn text<T: ToTokens>(node: &T) -> String {
    let mut out = String::new();
    tokens(node.to_token_stream(), &mut out);
    out.replace("  ", " ").trim().to_owned()
}

fn tokens(stream: TokenStream, out: &mut String) {
    let mut word = false;
    let mut joined = false;
    for tree in stream {
        match tree {
            TokenTree::Ident(ident) => {
                if word {
                    out.push(' ');
                }
                out.push_str(&ident.to_string());
                word = true;
                joined = false;
            }
            TokenTree::Literal(literal) => {
                if word {
                    out.push(' ');
                }
                out.push_str(&literal.to_string());
                word = true;
                joined = false;
            }
            TokenTree::Punct(punct) => {
                let c = punct.as_char();
                let after_joint = joined;
                joined = punct.spacing() == Spacing::Joint;
                word = false;
                match c {
                    ',' | ';' => out.push_str(&format!("{c} ")),
                    ':' if joined || after_joint => out.push(':'),
                    ':' => out.push_str(": "),
                    '-' if joined => out.push_str(" -"),
                    '>' if after_joint && out.ends_with('-') => out.push_str("> "),
                    '+' | '=' if !joined && !after_joint => out.push_str(&format!(" {c} ")),
                    '\'' => {
                        if out.ends_with(|last: char| last.is_alphanumeric()) {
                            out.push(' ');
                        }
                        out.push('\'');
                    }
                    _ => out.push(c),
                }
            }
            TokenTree::Group(group) => {
                let (open, close) = match group.delimiter() {
                    Delimiter::Parenthesis => ("(", ")"),
                    Delimiter::Bracket => ("[", "]"),
                    Delimiter::Brace => ("{ ", " }"),
                    Delimiter::None => ("", ""),
                };
                if word && group.delimiter() == Delimiter::Brace {
                    out.push(' ');
                }
                out.push_str(open);
                let mut inner = String::new();
                tokens(group.stream(), &mut inner);
                out.push_str(inner.trim_end());
                out.push_str(close);
                word = false;
                joined = false;
            }
        }
    }
}

fn optional(value: Option<String>) -> String {
    value.map_or_else(|| "null".to_owned(), |value| quoted(&value))
}

fn quoted(value: &str) -> String {
    let mut out = String::with_capacity(value.len() + 2);
    out.push('"');
    for c in value.chars() {
        match c {
            '"' => out.push_str("\\\""),
            '\\' => out.push_str("\\\\"),
            '\n' => out.push_str("\\n"),
            '\r' => out.push_str("\\r"),
            '\t' => out.push_str("\\t"),
            c if (c as u32) < 0x20 => write!(out, "\\u{:04x}", c as u32).unwrap(),
            c => out.push(c),
        }
    }
    out.push('"');
    out
}
