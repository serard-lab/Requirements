<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcBuild001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILD_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILD_001;
        $builder = new ProbeBuilder();
        $built = $builder->buildAsync()->await();
        $reference = $built->valueOrThrow();
        S::expectThat($ac, $built->isSuccess() && $reference->isResolved() && $reference->resolved() === 'made');
        S::expectThat($ac, $builder->calls === ['validate', 'instantiate']);
    }
}
