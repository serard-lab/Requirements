<?php

declare(strict_types=1);

namespace Library;

#[\Attribute]
final class StoredAttribute
{
    // The state goes here.

    public function name(): ?string
    {
        throw new \LogicException('Not yet implemented');
    }

    public function setName(?string $name): void
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return class-string|null
     */
    public function kind(): ?string
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param class-string|null $kind
     */
    public function setKind(?string $kind): void
    {
        throw new \LogicException('Not yet implemented');
    }
}
