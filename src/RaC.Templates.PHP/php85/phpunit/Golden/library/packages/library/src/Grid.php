<?php

declare(strict_types=1);

namespace Library;

final class Grid
{
    // The state goes here.

    public function item(int $row, int $column): string
    {
        throw new \LogicException('Not yet implemented');
    }

    public function setItem(int $row, int $column, string $value): void
    {
        throw new \LogicException('Not yet implemented');
    }

    public function tryFind(string $name): ?int
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return \Iterator<int, int>
     */
    public function positions(): \Iterator
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return iterable<array{string, int|null}>
     */
    public function pairs(): iterable
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param class-string $kind
     */
    public function validate(string $kind): ValidationError
    {
        throw new \LogicException('Not yet implemented');
    }
}
