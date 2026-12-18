<?php

declare(strict_types=1);

namespace Library;

/**
 * @template T
 * @implements IStore<T>
 */
abstract class AbstractStore implements IStore
{
    // The state goes here.

    /**
     * LIBRARY:OP-LOAD
     *
     * @return \Amp\Future<T>
     */
    public function loadAsync(?\Amp\Cancellation $token = null): \Amp\Future
    {
        throw new \LogicException('Not yet implemented: LIBRARY:OP-LOAD');
    }

    public function key(): string
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param T $value
     * @return \Amp\Future<null>
     */
    protected function saveAsync(mixed $value, ?\Amp\Cancellation $token = null): \Amp\Future
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param T $value
     */
    abstract protected function check(mixed $value): \Throwable;

    protected static function describe(mixed $value): string
    {
        throw new \LogicException('Not yet implemented');
    }
}
