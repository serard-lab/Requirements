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

final class AcDict003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_DICT_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_DICT_003;
        $shared = new ItemBuilder()->withName('shared');
        $built = S::itemDictionary()->withBuilder('a', $shared)->withBuilder('b', $shared)->buildAsync(new VisitedObjects())->await();
        S::expectThat($ac, $built['a'] === $built['b'] && $shared->instantiations === 1);
        // The value builders see the visited objects of the parent: one that the parent visited is not built again.
        $visited = new VisitedObjects();
        $pending = new ItemBuilder();
        $visited->isVisited($pending, $pending);
        $caught = S::thrown(static fn(): mixed => S::itemDictionary()->withBuilder('a', $pending)->buildAsync($visited)->await());
        S::expectThat($ac, $caught instanceof ReferenceNotResolvedException);
    }
}
