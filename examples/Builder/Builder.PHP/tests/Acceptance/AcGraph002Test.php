<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Member;
use Builder\Tests\Samples as S;
use Builder\Tests\TeamBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGraph002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GRAPH_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_GRAPH_002;
        $team = new TeamBuilder('Core', 'Ada', 'Grace')->buildAsync()->await()->valueOrThrow()->resolved();
        $names = array_map(static fn(Member $member): string => $member->name, $team->members);
        S::expectThat($ac, $team->name === 'Core' && $names === ['Ada', 'Grace']);
        S::expectThat($ac, array_all($team->members, static fn(Member $member): bool => $member->team === $team));
    }
}
