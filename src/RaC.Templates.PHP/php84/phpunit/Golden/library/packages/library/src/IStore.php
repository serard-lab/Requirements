<?php

declare(strict_types=1);

namespace Library;

/**
 * @template T
 */
interface IStore
{
    /**
     * @return \Amp\Future<T>
     */
    public function loadAsync(?\Amp\Cancellation $token = null): \Amp\Future;

    public function key(): string;
}
