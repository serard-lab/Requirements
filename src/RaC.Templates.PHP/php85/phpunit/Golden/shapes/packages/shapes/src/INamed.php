<?php

declare(strict_types=1);

namespace Shapes;

/**
 * @template T
 */
interface INamed
{
    public function name(): string;

    public function nick(): ?string;

    public function setNick(?string $nick): void;

    public function rename(string $name): void;

    /**
     * @param callable(T): bool $each
     * @return list<T>
     */
    public function visit(callable $each): array;
}
