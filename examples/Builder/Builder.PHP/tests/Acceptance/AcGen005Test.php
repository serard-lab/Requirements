<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\StrictProductBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen005Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_005->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_005;
        $built = new StrictProductBuilder()->withName('Pen')->withTag('a')->withTag('')->withTag('b')->withTag('')->buildAsync()->await();
        S::expectThat($ac, $built->isFailure() && S::same(S::members($built->validationResult()), 'ProductBuilder.tags[1]', 'ProductBuilder.tags[3]'));
        S::expectThat($ac, S::same(S::messages($built->validationResult()), 'Tag 1 is empty.', 'Tag 3 is empty.'));
    }
}
