<?php

declare(strict_types=1);

namespace Library;

/**
 * @template T
 */
final readonly class Parcel
{
    /**
     * @param T $content
     */
    public function __construct(public mixed $content) {}

    /**
     * @return T
     */
    public function open(): mixed
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @template U
     * @param callable(T): U $map
     * @return PendingParcel<U>
     */
    public function wrap(callable $map): PendingParcel
    {
        throw new \LogicException('Not yet implemented');
    }
}
