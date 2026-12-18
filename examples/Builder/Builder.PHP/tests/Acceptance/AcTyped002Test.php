<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\NullCancellation;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\TypedProbeBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\TypedResult;

final class AcTyped002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TYPED_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_TYPED_002;
        $builder = new TypedProbeBuilder();
        $built = $builder->buildResultAsync(new NullCancellation())->await();
        S::expectThat($ac, $built == TypedResult::success('typed') && $builder->instantiations === 1);
    }
}
