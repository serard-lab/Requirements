<?php

declare(strict_types=1);

namespace Library;

/**
 * @template TKey
 * @implements \IteratorAggregate<TKey, iterable<string>>
 * @implements \ArrayAccess<TKey, iterable<string>>
 */
class Index implements \IteratorAggregate, \Countable, \ArrayAccess
{
    // The state goes here.

    /**
     * @template TKey2
     * @param callable(TKey2, TKey2): bool $comparer
     * @return Index<TKey2>
     */
    public static function withComparer(callable $comparer): Index
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return \Iterator<TKey, iterable<string>>
     */
    public function getIterator(): \Iterator
    {
        throw new \LogicException('Not yet implemented');
    }

    public function count(): int
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param TKey $offset
     */
    public function offsetExists(mixed $offset): bool
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param TKey $offset
     * @return iterable<string>
     */
    public function offsetGet(mixed $offset): mixed
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param TKey|null $offset
     * @param iterable<string> $value
     */
    public function offsetSet(mixed $offset, mixed $value): void
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param TKey $offset
     */
    public function offsetUnset(mixed $offset): void
    {
        throw new \LogicException('Not yet implemented');
    }
}
