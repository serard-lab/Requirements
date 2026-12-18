<?php

declare(strict_types=1);

namespace Shapes;

final readonly class Node implements IMessage
{
    public function __construct(public float $value, public ?Node $next) {}
}
