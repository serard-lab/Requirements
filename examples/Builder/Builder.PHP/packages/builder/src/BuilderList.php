<?php

declare(strict_types=1);

namespace Builder;

/**
 * A list of builders, which makes them and hands out their references.
 *
 * PHP checks no type argument, so the list takes the class of its builders, which new makes.
 *
 * @template TClass of object
 * @template TBuilder of IReferenceBuilder<TClass>
 * @implements \IteratorAggregate<int, TBuilder>
 * @implements \ArrayAccess<int, TBuilder>
 */
class BuilderList implements \IteratorAggregate, \Countable, \ArrayAccess
{
    /**
     * @var list<TBuilder>
     */
    private array $builders = [];

    /**
     * @param class-string<TBuilder> $builderClass
     */
    public function __construct(private readonly string $builderClass) {}

    /**
     * BUILDER:OP-BUILDER-LIST-AS-REFERENCE-LIST
     *
     * @return ReferenceList<TClass>
     */
    public function asReferenceList(): ReferenceList
    {
        return ReferenceList::withReferences(
            array_map(static fn(IReferenceBuilder $builder): Reference => $builder->reference(), $this->builders),
        );
    }

    /**
     * BUILDER:OP-BUILDER-LIST-NEW
     *
     * @param callable(TBuilder): mixed $body
     */
    public function new(callable $body): static
    {
        $builder = new $this->builderClass();
        $body($builder);
        $this->builders[] = $builder;
        return $this;
    }

    /**
     * @return \Iterator<int, TBuilder>
     */
    public function getIterator(): \Iterator
    {
        return new \ArrayIterator($this->builders);
    }

    public function count(): int
    {
        return count($this->builders);
    }

    /**
     * @param int $offset
     */
    public function offsetExists(mixed $offset): bool
    {
        return isset($this->builders[$offset]);
    }

    /**
     * @param int $offset
     * @return TBuilder
     * @throws \OutOfRangeException When no builder has the index.
     */
    public function offsetGet(mixed $offset): mixed
    {
        return $this->builders[$offset] ?? throw new \OutOfRangeException("No index {$offset}.");
    }

    /**
     * Adds a builder, with $list[] = $builder, or replaces the builder at an index.
     *
     * @param int|null $offset
     * @param TBuilder $value
     * @throws \OutOfRangeException When no builder has the index.
     */
    public function offsetSet(mixed $offset, mixed $value): void
    {
        if ($offset === null) {
            $this->builders[] = $value;
            return;
        }
        if (!isset($this->builders[$offset])) {
            throw new \OutOfRangeException("No index {$offset}.");
        }
        $this->builders[$offset] = $value;
    }

    /**
     * Removes the builder at an index, and moves those after it down.
     *
     * @param int $offset
     */
    public function offsetUnset(mixed $offset): void
    {
        array_splice($this->builders, $offset, 1);
    }
}
