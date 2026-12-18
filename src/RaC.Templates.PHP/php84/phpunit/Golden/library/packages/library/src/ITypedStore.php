<?php

declare(strict_types=1);

namespace Library;

/**
 * @template T
 * @template TError of \Throwable
 */
interface ITypedStore
{
    /**
     * @return array{string, int}
     */
    public function typedKey(): array;
}
