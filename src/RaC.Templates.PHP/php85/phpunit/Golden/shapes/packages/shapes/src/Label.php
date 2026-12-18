<?php

declare(strict_types=1);

namespace Shapes;

final readonly class Label implements ITagged
{
    /**
     * @param list<string>|null $tags
     */
    public function __construct(public string $title, public ?array $tags, public Color $color) {}

    public function title(): string
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return list<string>|null
     */
    public function tags(): ?array
    {
        throw new \LogicException('Not yet implemented');
    }

    public function color(): Color
    {
        throw new \LogicException('Not yet implemented');
    }
}
