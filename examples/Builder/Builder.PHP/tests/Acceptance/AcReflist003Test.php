<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Reference;
use Builder\ReferenceList;
use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcReflist003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_REFLIST_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_REFLIST_003;
        $a = new Item('a');
        $b = new Item('b');
        $c = new Item('c');
        $d = new Item('d');
        /** @var ReferenceList<Item> $items */
        $items = new ReferenceList();
        $items->addReference(Reference::resolvedTo($a));
        $items->add($b);
        $items->insert(0, $c);
        S::expectThat($ac, $items->asEnumerable() === [$c, $a, $b]);
        $items->setItem(1, $d);
        S::expectThat($ac, $items->asEnumerable() === [$c, $d, $b] && $items->count() === 3);
        $items->removeAt(0);
        S::expectThat($ac, $items->remove($b) && !$items->remove($a) && $items->count() === 1 && $items->asEnumerable() === [$d]);
        $items->clear();
        S::expectThat($ac, $items->count() === 0);
    }
}
