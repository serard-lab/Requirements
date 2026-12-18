<?php

declare(strict_types=1);

namespace Builder;

/**
 * A list of references, which reads as the list of their objects.
 *
 * Iteration and queries skip the references that are not resolved yet, while indexes count every reference. Items
 * compare by identity, with ===, as C# compares classes that do not override Equals.
 *
 * @template TClass of object
 * @implements IReferenceList<TClass>
 */
class ReferenceList implements IReferenceList
{
    /**
     * @var list<Reference<TClass>>
     */
    private array $references = [];

    /**
     * A list that holds these references, as C#'s constructor with a list.
     *
     * @template TClass2 of object
     * @param iterable<Reference<TClass2>> $references
     * @return ReferenceList<TClass2>
     */
    public static function withReferences(iterable $references): ReferenceList
    {
        /** @var ReferenceList<TClass2> $list */
        $list = new self();
        foreach ($references as $reference) {
            $list->addReference($reference);
        }
        return $list;
    }

    /**
     * The objects of the resolved references.
     *
     * @return list<TClass>
     */
    public function queryable(): array
    {
        return $this->asEnumerable();
    }

    /**
     * The number of references, resolved or not.
     */
    public function count(): int
    {
        return count($this->references);
    }

    public function isReadOnly(): bool
    {
        return false;
    }

    /**
     * The object of the reference at an index, as C#'s indexer.
     *
     * @return TClass
     * @throws \OutOfRangeException When no reference has the index.
     * @throws ReferenceNotResolvedException When the reference is not resolved.
     */
    public function item(int $index): object
    {
        return $this->at($index)->resolved();
    }

    /**
     * Replaces the reference at an index with a reference to an object.
     *
     * @param TClass $value
     * @throws \OutOfRangeException When no reference has the index.
     */
    public function setItem(int $index, object $value): void
    {
        $this->at($index);
        array_splice($this->references, $index, 1, [Reference::resolvedTo($value)]);
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-AS-ENUMERABLE
     *
     * @return list<TClass>
     */
    public function asEnumerable(): array
    {
        $items = [];
        foreach ($this->references as $reference) {
            if ($reference->isResolved()) {
                $items[] = $reference->resolved();
            }
        }
        return $items;
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-ADD-REFERENCE
     *
     * @param Reference<TClass> $reference
     */
    public function addReference(Reference $reference): void
    {
        $this->references[] = $reference;
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-ADD
     *
     * @param TClass $instance
     */
    public function add(object $instance): void
    {
        $this->addReference(Reference::resolvedTo($instance));
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-CONTAINS-REFERENCE
     *
     * @param Reference<TClass> $reference
     */
    public function containsReference(Reference $reference): bool
    {
        return in_array($reference, $this->references, true);
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-CONTAINS
     *
     * @param TClass $instance
     */
    public function contains(object $instance): bool
    {
        return in_array($instance, $this->asEnumerable(), true);
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-ELEMENT-AT
     *
     * @return TClass
     */
    public function elementAt(int $index): object
    {
        return $this->item($index);
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-ANY-MATCHING
     *
     * @param callable(TClass): bool $value
     */
    public function anyMatching(callable $value): bool
    {
        return array_any($this->asEnumerable(), static fn(object $item): bool => $value($item));
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-ANY
     */
    public function any(): bool
    {
        return $this->asEnumerable() !== [];
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-ALL
     *
     * False as soon as a reference is not resolved, and true for an empty list.
     *
     * @param callable(TClass): bool $value
     */
    public function all(callable $value): bool
    {
        return array_all(
            $this->references,
            static fn(Reference $reference): bool => $reference->isResolved() && $value($reference->resolved()),
        );
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-WHERE
     *
     * @param callable(TClass): bool $predicate
     * @return list<TClass>
     */
    public function where(callable $predicate): array
    {
        return array_values(array_filter($this->asEnumerable(), static fn(object $item): bool => $predicate($item)));
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-SELECT
     *
     * @template TOtherClass
     * @param callable(TClass): TOtherClass $mapper
     * @return list<TOtherClass>
     */
    public function select(callable $mapper): array
    {
        return array_map(static fn(object $item): mixed => $mapper($item), $this->asEnumerable());
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-INDEX-OF
     *
     * The index of the reference to an object, among every reference.
     *
     * @param TClass $item
     * @throws \OutOfBoundsException When no reference has the object.
     */
    public function indexOf(object $item): int
    {
        $index = $this->find($item);
        if ($index === null) {
            throw new \OutOfBoundsException('Item not found');
        }
        return $index;
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-INSERT
     *
     * @param TClass $item
     * @throws \OutOfRangeException When the index is not in the list, or just after it.
     */
    public function insert(int $index, object $item): void
    {
        if ($index < 0 || $index > count($this->references)) {
            throw new \OutOfRangeException("No index {$index}.");
        }
        array_splice($this->references, $index, 0, [Reference::resolvedTo($item)]);
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-REMOVE-AT
     *
     * @throws \OutOfRangeException When no reference has the index.
     */
    public function removeAt(int $index): void
    {
        $this->at($index);
        array_splice($this->references, $index, 1);
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-CLEAR
     */
    public function clear(): void
    {
        $this->references = [];
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-COPY-TO
     *
     * Copies the objects into an array from an index. PHP passes arrays by value, so the array is passed by reference.
     *
     * @param array<int, TClass|null> $array
     * @param-out array<int, TClass|null> $array
     */
    public function copyTo(array &$array, int $arrayIndex): void
    {
        foreach ($this->asEnumerable() as $offset => $item) {
            $array[$arrayIndex + $offset] = $item;
        }
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-REMOVE
     *
     * @param TClass $item
     */
    public function remove(object $item): bool
    {
        $index = $this->find($item);
        if ($index === null) {
            return false;
        }
        array_splice($this->references, $index, 1);
        return true;
    }

    /**
     * BUILDER:OP-REFERENCE-LIST-GET-ENUMERATOR
     *
     * @return \Iterator<int, TClass>
     */
    public function getEnumerator(): \Iterator
    {
        return $this->getIterator();
    }

    /**
     * @return \Iterator<int, TClass>
     */
    public function getIterator(): \Iterator
    {
        return new \ArrayIterator($this->asEnumerable());
    }

    /**
     * The index of the first resolved reference to an object, or null.
     *
     * @param TClass $item
     */
    private function find(object $item): ?int
    {
        foreach ($this->references as $index => $reference) {
            if ($reference->isResolved() && $reference->resolved() === $item) {
                return $index;
            }
        }
        return null;
    }

    /**
     * The reference at an index. Negative indexes are refused, as in C#.
     *
     * @return Reference<TClass>
     * @throws \OutOfRangeException When no reference has the index.
     */
    private function at(int $index): Reference
    {
        if ($index < 0 || $index >= count($this->references)) {
            throw new \OutOfRangeException("No index {$index}.");
        }
        return $this->references[$index];
    }
}
