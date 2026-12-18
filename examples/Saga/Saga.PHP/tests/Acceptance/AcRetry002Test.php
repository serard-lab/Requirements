<?php

declare(strict_types=1);

namespace Saga\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Saga\PaymentRejected;
use Saga\ReleaseStock;
use Saga\RequestPayment;
use Saga\Requirements\Ids;
use Saga\Tests\Samples as S;

final class AcRetry002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_RETRY_002->value)]
    public function check(): void
    {
        // The switch controls the retry feature, so its checks run only where it is on.
        $ac = Ids::AC_RETRY_002;
        $saga = S::awaitingPayment(true);
        S::expectThat($ac, $saga->handle(new PaymentRejected(S::ORDER, 'E7', 1)) == new RequestPayment(S::ORDER, 2));
        S::expectThat($ac, $saga->handle(new PaymentRejected(S::ORDER, 'E8', 1)) === null);
        S::expectThat($ac, $saga->handle(new PaymentRejected(S::ORDER, 'E9', 2)) == new ReleaseStock(S::ORDER));
        S::expectThat($ac, $saga->handle(new PaymentRejected(S::ORDER, 'E10', 2)) === null);
    }
}
