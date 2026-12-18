<?php

declare(strict_types=1);

namespace BuilderGen;

use PhpParser\Comment\Doc;
use PhpParser\Modifiers;
use PhpParser\Node;
use PhpParser\Node\Expr\ClassConstFetch;
use PhpParser\Node\Scalar\String_;
use PhpParser\Node\Stmt\Class_;
use PhpParser\Node\Stmt\ClassMethod;
use PhpParser\Node\Stmt\Property;
use PhpParser\NodeFinder;
use PhpParser\NodeTraverser;
use PhpParser\NodeVisitor\NameResolver;
use PhpParser\ParserFactory;

/**
 * Reads the classes that BuilderAttribute marks in a PHP file.
 *
 * Their properties are the public ones that a builder can set: not static, not readonly, and without a private or
 * protected set. Promoted constructor parameters count, in their place. The PHPDoc type of a property, or of the
 * parameter that promotes it, gives the items of an array: list<T> or array<K, V>.
 */
final class Reader
{
    private const string ATTRIBUTE = 'Builder\\BuilderAttribute';

    /**
     * @return list<Target>
     * @throws \InvalidArgumentException When a target cannot have a builder, with the reason.
     * @throws \PhpParser\Error When the file is not PHP.
     */
    public static function read(string $path, string $code): array
    {
        $statements = (new ParserFactory())->createForNewestSupportedVersion()->parse($code) ?? [];
        $statements = (new NodeTraverser(new NameResolver()))->traverse($statements);
        $targets = [];
        foreach ((new NodeFinder())->findInstanceOf($statements, Class_::class) as $class) {
            $attribute = self::attribute($class);
            if ($attribute !== null && $class->namespacedName !== null) {
                $targets[] = self::target($path, $class, $class->namespacedName, $attribute);
            }
        }
        return $targets;
    }

    private static function attribute(Class_ $class): ?Node\Attribute
    {
        foreach ($class->attrGroups as $group) {
            foreach ($group->attrs as $attribute) {
                if ($attribute->name->toString() === self::ATTRIBUTE) {
                    return $attribute;
                }
            }
        }
        return null;
    }

    private static function target(string $path, Class_ $class, Node\Name $name, Node\Attribute $attribute): Target
    {
        $namespace = $name->slice(0, -1)?->toString() ?? '';
        $instantiation = 'init';
        $exception = null;
        foreach ($attribute->args as $argument) {
            $option = $argument->name?->toString();
            if ($option === 'instantiation' && $argument->value instanceof String_) {
                $instantiation = $argument->value->value;
            } elseif ($option === 'exception' && $argument->value instanceof ClassConstFetch && $argument->value->class instanceof Node\Name) {
                $exception = self::className($argument->value->class->toString(), $namespace);
            } else {
                throw new \InvalidArgumentException(
                    "{$name}: BuilderAttribute takes instantiation: '...' and exception: X::class, by name.",
                );
            }
        }
        if (!in_array($instantiation, ['init', 'ctor', 'custom'], true) && !str_starts_with($instantiation, 'factory:')) {
            throw new \InvalidArgumentException("{$name}: instantiation is init, ctor, custom or factory:<method>, not {$instantiation}.");
        }
        return new Target($namespace, $name->getLast(), $path, self::fields($class, $namespace), $instantiation, $exception);
    }

    /**
     * @return list<Field>
     */
    private static function fields(Class_ $class, string $namespace): array
    {
        $fields = [];
        foreach ($class->stmts as $statement) {
            if ($statement instanceof Property && self::settable($statement->flags) && $statement->type !== null) {
                foreach ($statement->props as $property) {
                    $type = self::type($statement->type, $namespace);
                    $fields[] = self::field($property->name->toString(), $type, self::varType($statement->getDocComment()));
                }
            } elseif ($statement instanceof ClassMethod && $statement->name->toString() === '__construct') {
                foreach ($statement->params as $parameter) {
                    if ($parameter->flags !== 0 && self::settable($parameter->flags) && $parameter->type !== null && $parameter->var instanceof Node\Expr\Variable && is_string($parameter->var->name)) {
                        $type = self::type($parameter->type, $namespace);
                        $docType = self::paramType($statement->getDocComment(), $parameter->var->name);
                        $fields[] = self::field($parameter->var->name, $type, $docType);
                    }
                }
            }
        }
        return $fields;
    }

    private static function settable(int $flags): bool
    {
        $hidden = Modifiers::PRIVATE | Modifiers::PROTECTED | Modifiers::STATIC | Modifiers::READONLY
            | Modifiers::PRIVATE_SET | Modifiers::PROTECTED_SET;
        return ($flags & $hidden) === 0;
    }

    private static function field(string $name, string $type, ?string $docType): Field
    {
        $bare = $docType === null ? null : preg_replace('/^\?|\|null$|^null\|/', '', $docType);
        $shape = match (true) {
            $bare !== null && preg_match('/^list<(.+)>$/', $bare, $list) === 1 => new Shape('list', trim($list[1])),
            $bare !== null && preg_match('/^array<([^,<>]+),\s*(.+)>$/', $bare, $map) === 1 => new Shape('map', trim($map[2]), trim($map[1])),
            default => new Shape('value'),
        };
        return new Field($name, $type, $docType, $shape);
    }

    /**
     * The native type as the generated code writes it: a class of the target's namespace by its short name, another one
     * fully qualified.
     */
    private static function type(Node $type, string $namespace): string
    {
        return match (true) {
            $type instanceof Node\NullableType => '?' . self::type($type->type, $namespace),
            $type instanceof Node\UnionType => implode('|', array_map(static fn(Node $part): string => self::type($part, $namespace), $type->types)),
            $type instanceof Node\IntersectionType => implode('&', array_map(static fn(Node $part): string => self::type($part, $namespace), $type->types)),
            $type instanceof Node\Name => self::className($type->toString(), $namespace),
            $type instanceof Node\Identifier => $type->toString(),
            default => throw new \InvalidArgumentException('builder-gen does not know the type ' . $type->getType() . '.'),
        };
    }

    private static function className(string $qualified, string $namespace): string
    {
        $prefix = $namespace === '' ? '' : "{$namespace}\\";
        if ($prefix !== '' && str_starts_with($qualified, $prefix) && !str_contains(substr($qualified, strlen($prefix)), '\\')) {
            return substr($qualified, strlen($prefix));
        }
        return '\\' . $qualified;
    }

    private static function varType(?Doc $doc): ?string
    {
        if ($doc === null || preg_match('/@var\s+(.+?)(?:\s+\$\w+)?\s*(?:\*\/)?$/m', $doc->getText(), $match) !== 1) {
            return null;
        }
        return $match[1];
    }

    private static function paramType(?Doc $doc, string $name): ?string
    {
        if ($doc === null || preg_match('/@param\s+(.+?)\s+\$' . preg_quote($name, '/') . '\b/', $doc->getText(), $match) !== 1) {
            return null;
        }
        return $match[1];
    }
}
