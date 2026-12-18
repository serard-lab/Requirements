<?php

declare(strict_types=1);

namespace Shapes;

final readonly class Options
{
    // The state goes here.

    public function count(): int
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return Options
     */
    public function withCount(int $count): static
    {
        throw new \LogicException('Not yet implemented');
    }

    public function note(): ?string
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return Options
     */
    public function withNote(?string $note): static
    {
        throw new \LogicException('Not yet implemented');
    }
}
