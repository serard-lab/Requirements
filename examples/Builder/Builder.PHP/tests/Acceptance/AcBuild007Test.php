<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\CancelledException;
use Amp\DeferredCancellation;
use Builder\Requirements\Ids;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcBuild007Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILD_007->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILD_007;
        // C#'s cancelled token is a cancelled Amp\Cancellation, and its OperationCanceledException is Amp\CancelledException.
        $source = new DeferredCancellation();
        $source->cancel();
        $cancelled = $source->getCancellation();
        $builder = new ProbeBuilder();
        $caught = S::thrown(static fn(): mixed => $builder->buildAsync(null, $cancelled)->await());
        S::expectThat($ac, $caught instanceof CancelledException);
        S::expectThat($ac, $builder->calls === []);
        // A built builder has nothing left to do: it returns its reference.
        $builder->buildAsync()->await();
        $again = $builder->buildAsync(null, $cancelled)->await();
        S::expectThat($ac, $again->isSuccess() && $again->valueOrThrow() === $builder->reference());
    }
}
