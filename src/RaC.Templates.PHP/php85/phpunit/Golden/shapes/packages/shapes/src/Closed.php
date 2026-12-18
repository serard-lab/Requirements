<?php

declare(strict_types=1);

namespace Shapes;

final readonly class Closed implements IEvent
{
    public function __construct(public int $at, public ?string $reason) {}
}
