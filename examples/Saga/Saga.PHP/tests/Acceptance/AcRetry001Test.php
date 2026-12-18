<?php

declare(strict_types=1);

namespace Saga\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Saga\PaymentRejected;
use Saga\RequestPayment;
use Saga\Requirements\Ids;
use Saga\Tests\Samples as S;

final class AcRetry001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_RETRY_001->value)]
    public function check(): void
    {
        // The switch controls the retry feature, so its checks run only where it is on.
        $ac = Ids::AC_RETRY_001;
        $saga = S::awaitingPayment(true);
        $first = new PaymentRejected(S::ORDER, 'E7', 1);
        S::expectThat($ac, $saga->handle($first) == new RequestPayment(S::ORDER, 2));
        S::expectThat($ac, $saga->handle($first) === null);
    }
}
