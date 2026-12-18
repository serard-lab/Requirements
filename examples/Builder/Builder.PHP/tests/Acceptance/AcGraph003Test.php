<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\MemberName;
use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use Builder\VisitedObjects;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGraph003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GRAPH_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_GRAPH_003;
        $visited = new VisitedObjects();
        $builder = new ProbeBuilder();
        S::expectThat($ac, !$visited->isVisited(null, $builder));
        $first = new MemberName('name', Item::class);
        $equal = new MemberName('name', Item::class);
        S::expectThat($ac, $first == $equal && $first !== $equal);
        S::expectThat($ac, !$visited->isVisited($first, $builder) && $visited->isVisited($first, $builder));
        S::expectThat($ac, !$visited->isVisited($equal, $builder) && $visited->isVisited($equal, $builder));
    }
}
