<?php

declare(strict_types=1);

namespace Builder\Tests;

/**
 * A team and its members, which refer to their team.
 */
final class Team
{
    /**
     * @var list<Member>
     */
    public array $members = [];

    public function __construct(public readonly string $name) {}
}
