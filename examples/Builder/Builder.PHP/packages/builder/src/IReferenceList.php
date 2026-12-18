<?php

declare(strict_types=1);

namespace Builder;

/**
 * @template TClass of object
 * @extends \IteratorAggregate<int, TClass>
 */
interface IReferenceList extends \IteratorAggregate, \Countable
{
    /**
     * @return iterable<TClass>
     */
    public function queryable(): iterable;

    /**
     * @return iterable<TClass>
     */
    public function asEnumerable(): iterable;

    /**
     * @return TClass
     */
    public function elementAt(int $index): mixed;

    /**
     * @param callable(TClass): bool $value
     */
    public function anyMatching(callable $value): bool;

    public function any(): bool;

    /**
     * @param Reference<TClass> $reference
     */
    public function addReference(Reference $reference): void;

    /**
     * @param Reference<TClass> $reference
     */
    public function containsReference(Reference $reference): bool;
}
