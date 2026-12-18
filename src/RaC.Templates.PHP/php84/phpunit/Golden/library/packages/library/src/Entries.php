<?php

declare(strict_types=1);

namespace Library;

/**
 * @template T of object
 * @implements \IteratorAggregate<int, T>
 * @implements \ArrayAccess<int, T>
 */
class Entries implements \IteratorAggregate, \Countable, \ArrayAccess
{
    // The state goes here.

    /**
     * @return list<T>
     */
    public function snapshot(): array
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return list<T>
     */
    public function recent(int $count): array
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return \Iterator<int, T>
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
     * @param int $offset
     */
    public function offsetExists(mixed $offset): bool
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param int $offset
     * @return T
     */
    public function offsetGet(mixed $offset): mixed
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param int|null $offset
     * @param T $value
     */
    public function offsetSet(mixed $offset, mixed $value): void
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param int $offset
     */
    public function offsetUnset(mixed $offset): void
    {
        throw new \LogicException('Not yet implemented');
    }
}
