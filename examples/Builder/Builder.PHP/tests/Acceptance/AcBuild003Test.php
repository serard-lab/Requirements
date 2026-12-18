<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use Builder\VisitedObjects;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcBuild003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILD_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILD_003;
        $builder = new ProbeBuilder();
        $reference = $builder->reference();
        S::expectThat($ac, !$reference->isResolved());
        $first = $builder->buildAsync()->await();
        $second = $builder->buildAsync(new VisitedObjects())->await();
        S::expectThat($ac, $first->valueOrThrow() === $reference && $second->valueOrThrow() === $reference);
        S::expectThat($ac, $builder->validations() === 1 && $builder->instantiations() === 1);
    }
}
