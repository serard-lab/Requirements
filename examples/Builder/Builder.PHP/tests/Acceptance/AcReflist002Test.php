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

final class AcReflist002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_REFLIST_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_REFLIST_002;
        $ab = new Item('ab');
        $equalToAb = new Item('ab');
        $abc = new Item('abc');
        /** @var Reference<Item> $unresolved */
        $unresolved = Reference::unresolved();
        $first = Reference::resolvedTo($ab);
        $items = ReferenceList::withReferences([$first, $unresolved, Reference::resolvedTo($abc)]);
        $named = static fn(string $name): \Closure => static fn(Item $item): bool => $item->name === $name;
        S::expectThat($ac, $items->any() && $items->anyMatching($named('abc')) && !$items->anyMatching($named('x')));
        S::expectThat($ac, !new ReferenceList()->any() && !ReferenceList::withReferences([$unresolved])->any());
        // all is false as soon as one reference is unresolved, and true for an empty list.
        $long = static fn(Item $item): bool => strlen($item->name) >= 2;
        S::expectThat($ac, !$items->all($long) && new ReferenceList()->all(static fn(): bool => false));
        S::expectThat($ac, ReferenceList::withReferences([$first, Reference::resolvedTo($abc)])->all($long));
        S::expectThat($ac, $items->where(static fn(Item $item): bool => strlen($item->name) > 2) === [$abc]);
        S::expectThat($ac, $items->select(static fn(Item $item): int => strlen($item->name)) === [2, 3]);
        // Items compare by identity: an equal item is another item.
        S::expectThat($ac, $items->contains($ab) && !$items->contains($equalToAb));
        S::expectThat($ac, $items->containsReference($first) && !$items->containsReference(Reference::resolvedTo($ab)));
        // An index counts the unresolved references too.
        S::expectThat($ac, $items->indexOf($abc) === 2);
        $missing = S::thrown(static fn(): mixed => $items->indexOf($equalToAb));
        S::expectThat($ac, $missing instanceof \OutOfBoundsException && $missing->getMessage() === 'Item not found');
    }
}
