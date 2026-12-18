<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Reference;
use Builder\ReferenceList;
use Builder\ReferenceNotResolvedException;
use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcReflist001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_REFLIST_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_REFLIST_001;
        // A reference list holds objects, as C#'s class constraint says: items stand for the specification's strings.
        $a = new Item('a');
        $b = new Item('b');
        /** @var ReferenceList<Item> $items */
        $items = ReferenceList::withReferences([Reference::resolvedTo($a), Reference::unresolved(), Reference::resolvedTo($b)]);
        S::expectThat($ac, $items->count() === 3 && count($items) === 3 && !$items->isReadOnly());
        S::expectThat($ac, S::names($items->asEnumerable()) === ['a', 'b'] && S::names($items->queryable()) === ['a', 'b']);
        S::expectThat($ac, S::names($items) === ['a', 'b'] && S::names($items->getEnumerator()) === ['a', 'b']);
        $blank = new Item('-');
        $copy = [$blank, $blank, $blank, $blank];
        $items->copyTo($copy, 1);
        S::expectThat($ac, $copy === [$blank, $a, $b, $blank]);
        S::expectThat($ac, $items->elementAt(0) === $a && $items->item(2) === $b);
        S::expectThat($ac, S::thrown(static fn(): mixed => $items->elementAt(1)) instanceof ReferenceNotResolvedException);
        S::expectThat($ac, S::thrown(static fn(): mixed => $items->item(1)) instanceof ReferenceNotResolvedException);
        // Some PHP functions count negative indexes from the end, and C# does not: the list refuses them.
        S::expectThat($ac, S::thrown(static fn(): mixed => $items->item(-1)) instanceof \OutOfRangeException);
        S::expectThat($ac, new ReferenceList()->asEnumerable() === []);
    }
}
