<?php

declare(strict_types=1);

namespace Result;

/**
 * @template T
 * @template E
 */
final readonly class Result
{
    // The state goes here.

    private function __construct() {}

    public function isOk(): bool
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return T
     */
    public function value(): mixed
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return E
     */
    public function error(): mixed
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @template T2
     * @param T2 $value
     * @return Result<T2, never>
     */
    public static function ok(mixed $value): Result
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @template E2
     * @param E2 $error
     * @return Result<never, E2>
     */
    public static function err(mixed $error): Result
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * RESULT:OP-MAP
     *
     * @template U
     * @param callable(T): U $transform
     * @return Result<U, E>
     */
    public function map(callable $transform): Result
    {
        throw new \LogicException('Not yet implemented: RESULT:OP-MAP');
    }
}
