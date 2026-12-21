"""Writes the declarations of the Python sources under folders as JSON, for rac design inspect.

python declarations.py <output.json> <folder>...

Each .py file is parsed by Python's own ast module: nothing is imported or run. A file that ast cannot parse has an
error with its line and column, and no declarations. Lines and columns count from 1. Annotations and expressions are
written as ast.unparse writes them, such as Sequence[str] | None.
"""

import ast
import json
import os
import sys

# The version of what this script writes, which PythonReader.Version must be.
VERSION = "1.0.0"


def text(node):
    return None if node is None else ast.unparse(node)


def place(node):
    return {"line": node.lineno, "column": node.col_offset + 1}


def parameters(arguments):
    """Each parameter in order, with its kind: positional, regular, star, keyword or double star."""
    found = []
    positional = arguments.posonlyargs + arguments.args
    defaults = [None] * (len(positional) - len(arguments.defaults)) + list(arguments.defaults)
    for index, argument in enumerate(positional):
        kind = "positional" if index < len(arguments.posonlyargs) else "regular"
        found.append({"name": argument.arg, **place(argument), "type": text(argument.annotation), "kind": kind, "default": text(defaults[index])})
    if arguments.vararg is not None:
        found.append({"name": arguments.vararg.arg, **place(arguments.vararg), "type": text(arguments.vararg.annotation), "kind": "star", "default": None})
    for argument, default in zip(arguments.kwonlyargs, arguments.kw_defaults):
        found.append({"name": argument.arg, **place(argument), "type": text(argument.annotation), "kind": "keyword", "default": text(default)})
    if arguments.kwarg is not None:
        found.append({"name": arguments.kwarg.arg, **place(arguments.kwarg), "type": text(arguments.kwarg.annotation), "kind": "double star", "default": None})
    return found


def function(node):
    return {
        "kind": "function",
        "name": node.name,
        **place(node),
        "async": isinstance(node, ast.AsyncFunctionDef),
        "decorators": [text(decorator) for decorator in node.decorator_list],
        "generics": [text(parameter) for parameter in getattr(node, "type_params", [])],
        "parameters": parameters(node.args),
        "returns": text(node.returns),
        "doc": ast.get_docstring(node),
    }


def statement(node):
    """A declaration of a module or of a class, or None for a statement that declares nothing."""
    if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)):
        return function(node)
    if isinstance(node, ast.ClassDef):
        return {
            "kind": "class",
            "name": node.name,
            **place(node),
            "decorators": [text(decorator) for decorator in node.decorator_list],
            "generics": [text(parameter) for parameter in getattr(node, "type_params", [])],
            "bases": [text(base) for base in node.bases],
            "keywords": [f"{keyword.arg}={text(keyword.value)}" for keyword in node.keywords],
            "doc": ast.get_docstring(node),
            "members": [member for member in map(statement, node.body) if member is not None],
        }
    if isinstance(node, ast.AnnAssign) and isinstance(node.target, ast.Name):
        return {"kind": "field", "name": node.target.id, **place(node), "type": text(node.annotation), "value": text(node.value)}
    if isinstance(node, ast.Assign) and all(isinstance(target, ast.Name) for target in node.targets):
        return {"kind": "assign", "name": ", ".join(target.id for target in node.targets), **place(node), "value": text(node.value)}
    if hasattr(ast, "TypeAlias") and isinstance(node, ast.TypeAlias):
        return {"kind": "alias", "name": node.name.id, **place(node), "value": text(node.value)}
    if isinstance(node, ast.ImportFrom):
        return {
            "kind": "import",
            "name": "." * node.level + (node.module or ""),
            **place(node),
            "names": [alias.name if alias.asname is None else f"{alias.name} as {alias.asname}" for alias in node.names],
        }
    if isinstance(node, ast.Import):
        return {"kind": "import", "name": "", **place(node), "names": [alias.name if alias.asname is None else f"{alias.name} as {alias.asname}" for alias in node.names]}
    return None


def read(path, shown):
    try:
        with open(path, encoding="utf-8") as file:
            tree = ast.parse(file.read(), filename=shown)
    except SyntaxError as error:
        return {"path": shown, "error": f"({error.lineno},{error.offset}): {error.msg}"}
    except (OSError, UnicodeDecodeError, ValueError) as error:
        return {"path": shown, "error": f"It cannot be read: {error}"}
    return {"path": shown, "error": None, "doc": ast.get_docstring(tree), "items": [item for item in map(statement, tree.body) if item is not None]}


def main(arguments):
    if len(arguments) < 2:
        print("usage: python declarations.py <output.json> <folder>...", file=sys.stderr)
        return 2
    output, folders = arguments[0], arguments[1:]
    paths = []
    for folder in folders:
        for root, _, names in os.walk(folder):
            paths.extend(os.path.relpath(os.path.join(root, name)).replace(os.sep, "/") for name in names if name.endswith(".py"))
    files = [read(path, path) for path in sorted(paths)]
    with open(output, "w", encoding="utf-8", newline="\n") as file:
        file.write(json.dumps({"reader": VERSION, "files": files}, ensure_ascii=False, separators=(",", ":")) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
