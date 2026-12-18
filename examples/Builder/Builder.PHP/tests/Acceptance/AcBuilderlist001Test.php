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

final class AcBuilderlist001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILDERLIST_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILDERLIST_001;
        /** @var BuilderList<Item, ItemBuilder> $builders */
        $builders = new BuilderList(ItemBuilder::class);
        $first = static fn(ItemBuilder $builder): ItemBuilder => $builder->withName('first');
        $second = static fn(ItemBuilder $builder): ItemBuilder => $builder->withName('second');
        S::expectThat($ac, $builders->new($first)->new($second) === $builders);
        S::expectThat($ac, count($builders) === 2);
        $built = [];
        foreach ($builders as $builder) {
            $built[] = $builder->buildAsync()->await()->valueOrThrow()->resolved()->name;
        }
        S::expectThat($ac, $built === ['first', 'second']);
    }
}
