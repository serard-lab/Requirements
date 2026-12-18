<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\NullCancellation;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\InvalidOperation;
use Builder\Tests\TypedProbeBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcTyped001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TYPED_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_TYPED_001;
        $builder = new TypedProbeBuilder('invalid', 'still invalid');
        $built = $builder->buildResultAsync(new NullCancellation())->await();
        $error = $built->isFailure() ? $built->error() : null;
        S::expectThat($ac, $error instanceof InvalidOperation && $error->getMessage() === 'invalid; still invalid');
        S::expectThat($ac, $builder->instantiations === 0);
    }
}
