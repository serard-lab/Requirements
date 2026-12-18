<?php

declare(strict_types=1);

namespace Library;

/**
 * @template T
 * @template TError of \Throwable
 * @implements ITypedStore<T, TError>
 * @extends AbstractStore<T>
 */
abstract class AbstractTypedStore extends AbstractStore implements ITypedStore
{
    // The state goes here.

    /**
     * @return \Amp\Future<T>
     */
    #[\Override]
    public function loadAsync(?\Amp\Cancellation $token = null): \Amp\Future
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param T $value
     */
    #[\Override]
    final protected function check(mixed $value): \Throwable
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return array{string, int}
     */
    public function typedKey(): array
    {
        throw new \LogicException('Not yet implemented');
    }
}
