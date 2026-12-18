<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\ItemBuilder;
use Builder\Tests\Samples as S;
use Builder\VisitedObjects;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcListbuilder001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_LISTBUILDER_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_LISTBUILDER_001;
        $a = new Item('a');
        $b = new Item('b');
        $builder = S::itemList();
        S::expectThat($ac, $builder->addConfigured(static fn(ItemBuilder $item): ItemBuilder => $item->withName('c')) === $builder);
        S::expectThat($ac, $builder->add($a) === $builder);
        S::expectThat($ac, $builder->addBuilder(new ItemBuilder()->withName('d')) === $builder);
        $builder->add($b);
        $built = $builder->buildAsync(new VisitedObjects())->await();
        S::expectThat($ac, S::names($built) === ['a', 'b', 'c', 'd']);
        S::expectThat($ac, $built[0] === $a && $built[1] === $b);
        S::expectThat($ac, S::itemList()->buildAsync(new VisitedObjects())->await() === []);
    }
}
