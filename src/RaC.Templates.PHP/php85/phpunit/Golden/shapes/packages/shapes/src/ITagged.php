<?php

declare(strict_types=1);

namespace Shapes;

interface ITagged
{
    public function title(): string;

    /**
     * @return list<string>|null
     */
    public function tags(): ?array;

    public function color(): Color;
}
