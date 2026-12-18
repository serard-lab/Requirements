<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\PointBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen006Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_006->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_006;
        $point = new PointBuilder()->withX(1)->withY(2)->buildAsync()->await()->valueOrThrow()->resolved();
        S::expectThat($ac, $point->x === 1 && $point->y === 2 && $point->madeByConstructor);
    }
}
