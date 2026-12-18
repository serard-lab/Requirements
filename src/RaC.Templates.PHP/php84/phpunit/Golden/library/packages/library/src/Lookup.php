<?php

declare(strict_types=1);

namespace Library;

/**
 * @template TKey
 * @template TValue
 * @template TMaker of AbstractStore<TValue>
 */
final class Lookup
{
    // The state goes here.

    /**
     * @param class-string<TMaker> $makerClass
     * @phpstan-ignore constructor.unusedParameter
     */
    public function __construct(string $makerClass)
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param TKey $key
     * @return TMaker
     */
    public function make(mixed $key): mixed
    {
        throw new \LogicException('Not yet implemented');
    }
}
