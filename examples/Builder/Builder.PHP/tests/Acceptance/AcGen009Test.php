<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\NullCancellation;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\StrictAccountBuilder;
use Builder\Tests\Targets\InvalidOperation;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen009Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_009->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_009;
        $failed = new StrictAccountBuilder()->buildResultAsync(new NullCancellation())->await();
        $error = $failed->isFailure() ? $failed->error() : null;
        S::expectThat($ac, $error instanceof InvalidOperation && $error->getMessage() === 'Owner is required.');
        $built = new StrictAccountBuilder()->withOwner('Ada')->buildResultAsync(new NullCancellation())->await();
        S::expectThat($ac, $built->isSuccess() && $built->valueOrThrow()->owner === 'Ada');
    }
}
