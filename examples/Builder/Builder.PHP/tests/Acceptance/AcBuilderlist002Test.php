<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\BuilderList;
use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\ItemBuilder;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcBuilderlist002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILDERLIST_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILDERLIST_002;
        /** @var BuilderList<Item, ItemBuilder> $builders */
        $builders = new BuilderList(ItemBuilder::class);
        $builders
            ->new(static fn(ItemBuilder $builder): ItemBuilder => $builder->withName('a'))
            ->new(static fn(ItemBuilder $builder): ItemBuilder => $builder->withName('b'));
        $references = $builders->asReferenceList();
        S::expectThat($ac, $references->count() === 2 && !$references->any());
        foreach ($builders as $builder) {
            S::expectThat($ac, $references->containsReference($builder->reference()));
        }
        foreach ($builders as $builder) {
            $builder->buildAsync()->await();
        }
        S::expectThat($ac, S::names($references) === ['a', 'b']);
    }
}
