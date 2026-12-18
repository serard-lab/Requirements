<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\ReferenceNotResolvedException;
use Builder\Requirements\Ids;
use Builder\Tests\ItemBuilder;
use Builder\Tests\Samples as S;
use Builder\VisitedObjects;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcListbuilder002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_LISTBUILDER_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_LISTBUILDER_002;
        $shared = new ItemBuilder()->withName('shared');
        $built = S::itemList()->addBuilder($shared)->addBuilder($shared)->buildAsync(new VisitedObjects())->await();
        S::expectThat($ac, count($built) === 2 && $built[0] === $built[1] && $shared->instantiations === 1);
        $visited = new VisitedObjects();
        $pending = new ItemBuilder();
        $visited->isVisited($pending, $pending);
        $caught = S::thrown(static fn(): mixed => S::itemList()->addBuilder($pending)->buildAsync($visited)->await());
        S::expectThat($ac, $caught instanceof ReferenceNotResolvedException);
    }
}
