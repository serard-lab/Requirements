<?php

declare(strict_types=1);

namespace Builder\Tests;

final class Member
{
    public ?Team $team = null;

    public function __construct(public readonly string $name) {}
}
