<?php

declare(strict_types=1);

namespace Library;

final class Shelves
{
    private function __construct() {}

    /**
     * LIBRARY:OP-FILL
     *
     * @template T
     * @template TStore of IStore<T>
     * @param TStore $store
     * @param iterable<T> $values
     * @return TStore
     */
    public static function fill(mixed $store, iterable $values): mixed
    {
        throw new \LogicException('Not yet implemented: LIBRARY:OP-FILL');
    }
}
