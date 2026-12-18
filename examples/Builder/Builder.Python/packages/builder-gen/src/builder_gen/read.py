"""Reads the classes of a source file that BuilderAttribute marks."""

import ast
from dataclasses import dataclass
from typing import Literal

type Kind = Literal["init", "ctor", "factory", "custom"]


@dataclass(frozen=True, slots=True)
class Instantiation:
    """How a builder makes its object, as BuilderAttribute.instantiation says."""

    kind: Kind
    method: str | None = None


@dataclass(frozen=True, slots=True)
class Shape:
    """What a field of a target holds: a value, a list of items or a dict."""

    kind: Literal["value", "list", "dict"]
    item: str | None = None
    key: str | None = None
    value: str | None = None


@dataclass(frozen=True, slots=True)
class Field:
    """A field that the builder sets: an annotated attribute of the target's class
    body, which is neither private nor a ClassVar."""

    name: str
    type: str
    """The type without None, as the source writes it, such as list[str]."""
    shape: Shape
    mentioned: tuple[str, ...]
    """The names that the type uses, which the generated module imports."""


@dataclass(frozen=True, slots=True)
class Target:
    """A class that BuilderAttribute marks."""

    name: str
    instantiation: Instantiation
    exception: str | None
    """The class of the errors of a typed builder."""
    fields: tuple[Field, ...]


@dataclass(frozen=True, slots=True)
class Source:
    """The targets of a source file, and how it brings the names that they use."""

    targets: tuple[Target, ...]
    imports: dict[str, str]
    """The import statement of each name that the source imports, by name."""
    declared: frozenset[str]
    """The names that the source declares, which the generated module imports from
    it."""


def read(file_name: str, text: str) -> Source:
    """Reads the targets of a source file.

    Raises:
        ValueError: When a target cannot have a builder, with the reason.
    """
    tree = ast.parse(text, filename=file_name)
    targets: list[Target] = []
    imports: dict[str, str] = {}
    declared: set[str] = set()
    for statement in tree.body:
        if isinstance(statement, ast.Import):
            for alias in statement.names:
                imports[alias.asname or alias.name.split(".")[0]] = ast.unparse(
                    ast.Import(names=[alias])
                )
        elif isinstance(statement, ast.ImportFrom):
            for alias in statement.names:
                imports[alias.asname or alias.name] = ast.unparse(
                    ast.ImportFrom(
                        module=statement.module, names=[alias], level=statement.level
                    )
                )
        elif isinstance(statement, ast.ClassDef | ast.TypeAlias):
            name = statement.name if isinstance(statement, ast.ClassDef) else None
            if isinstance(statement, ast.TypeAlias) and isinstance(
                statement.name, ast.Name
            ):
                name = statement.name.id
            if name is not None:
                declared.add(name)
            if isinstance(statement, ast.ClassDef):
                marker = _marker(statement)
                if marker is not None:
                    targets.append(_target(statement, marker, file_name))
    return Source(tuple(targets), imports, frozenset(declared))


def _marker(node: ast.ClassDef) -> ast.Call | None:
    """The BuilderAttribute(...) decorator of a class, if any."""
    for decorator in node.decorator_list:
        if isinstance(decorator, ast.Call) and _name(decorator.func) == (
            "BuilderAttribute"
        ):
            return decorator
    return None


def _name(node: ast.expr) -> str | None:
    if isinstance(node, ast.Name):
        return node.id
    if isinstance(node, ast.Attribute):
        return node.attr
    return None


def _target(node: ast.ClassDef, marker: ast.Call, file_name: str) -> Target:
    where = f"{file_name}: {node.name}"
    if node.type_params:
        raise ValueError(
            f"{where} is generic; builder-gen writes builders of plain classes only."
        )
    if marker.args:
        raise ValueError(f"{where}: BuilderAttribute takes keyword arguments only.")
    instantiation = Instantiation("init")
    exception: str | None = None
    for keyword in marker.keywords:
        if keyword.arg == "instantiation":
            value = keyword.value
            if not (isinstance(value, ast.Constant) and isinstance(value.value, str)):
                raise ValueError(f"{where}: instantiation must be a literal text.")
            instantiation = _instantiation(value.value, where)
        elif keyword.arg == "exception":
            exception = ast.unparse(keyword.value)
        else:
            raise ValueError(f"{where} has an unknown BuilderAttribute option.")
    fields = tuple(
        _field(statement.target.id, statement.annotation)
        for statement in node.body
        if isinstance(statement, ast.AnnAssign)
        and isinstance(statement.target, ast.Name)
        and not statement.target.id.startswith("_")
        and not _is_class_var(statement.annotation)
    )
    return Target(node.name, instantiation, exception, fields)


def _instantiation(text: str, where: str) -> Instantiation:
    if text in ("init", "ctor", "custom"):
        kind: Kind = (
            "init" if text == "init" else "ctor" if text == "ctor" else "custom"
        )
        return Instantiation(kind)
    if text.startswith("factory:") and len(text) > len("factory:"):
        return Instantiation("factory", text.removeprefix("factory:"))
    raise ValueError(f"{where} has an unknown instantiation {text}.")


def _is_class_var(annotation: ast.expr) -> bool:
    base = annotation.value if isinstance(annotation, ast.Subscript) else annotation
    return _name(base) in ("ClassVar", "Final")


def _field(name: str, written: ast.expr) -> Field:
    annotation = _defined(written)
    return Field(
        name,
        ast.unparse(annotation),
        _shape(annotation),
        tuple(_mentioned(annotation)),
    )


def _defined(annotation: ast.expr) -> ast.expr:
    """The type without None, such as str for str | None."""
    members = _union(annotation)
    kept = [
        member
        for member in members
        if not (isinstance(member, ast.Constant) and member.value is None)
    ]
    if len(kept) == len(members):
        return annotation
    result = kept[0]
    for member in kept[1:]:
        result = ast.BinOp(left=result, op=ast.BitOr(), right=member)
    return result


def _union(annotation: ast.expr) -> list[ast.expr]:
    if isinstance(annotation, ast.BinOp) and isinstance(annotation.op, ast.BitOr):
        return [*_union(annotation.left), *_union(annotation.right)]
    return [annotation]


def _shape(annotation: ast.expr) -> Shape:
    if isinstance(annotation, ast.Subscript):
        base = _name(annotation.value)
        arguments = (
            annotation.slice.elts
            if isinstance(annotation.slice, ast.Tuple)
            else [annotation.slice]
        )
        if base == "list" and len(arguments) == 1:
            return Shape("list", item=ast.unparse(arguments[0]))
        if base == "dict" and len(arguments) == 2:
            return Shape(
                "dict", key=ast.unparse(arguments[0]), value=ast.unparse(arguments[1])
            )
    return Shape("value")


def _mentioned(annotation: ast.expr) -> list[str]:
    """The names that a type uses, such as OrderLine for dict[str, OrderLine]. A
    dotted name gives its first part, the module."""
    return [node.id for node in ast.walk(annotation) if isinstance(node, ast.Name)]
