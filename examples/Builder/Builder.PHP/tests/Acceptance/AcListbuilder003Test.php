<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\ItemBuilder;
use Builder\Tests\Samples as S;
use Builder\VisitedObjects;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcListbuilder003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_LISTBUILDER_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_LISTBUILDER_003;
        // C#'s InvalidOperationException is the LogicException of valueOrThrow on the failed build of the item.
        $builder = S::itemList()->addConfigured(static fn(ItemBuilder $item): ItemBuilder => $item->invalid());
        $caught = S::thrown(static fn(): mixed => $builder->buildAsync(new VisitedObjects())->await());
        S::expectThat($ac, $caught instanceof \LogicException && $caught->getMessage() === 'Cannot get value from a failed result.');
    }
}
