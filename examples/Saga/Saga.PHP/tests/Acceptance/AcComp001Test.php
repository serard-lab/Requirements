<?php

declare(strict_types=1);

namespace Saga\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Saga\OrderCancelled;
use Saga\PaymentRejected;
use Saga\ReleaseStock;
use Saga\Requirements\Ids;
use Saga\StockReleased;
use Saga\Tests\Samples as S;

final class AcComp001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_COMP_001->value)]
    public function check(): void
    {
        // Without retry only, as C#'s IWhenDisabled<RetrySwitch>.
        $ac = Ids::AC_COMP_001;
        $saga = S::awaitingPayment(false);
        $last = new PaymentRejected(S::ORDER, 'E7', 1);
        S::expectThat($ac, $saga->handle($last) == new ReleaseStock(S::ORDER));
        S::expectThat($ac, $saga->handle($last) === null);
        S::expectThat($ac, $saga->handle(new StockReleased(S::ORDER)) == new OrderCancelled(S::ORDER));
        S::expectThat($ac, $saga->handle(new StockReleased(S::ORDER)) === null);
    }
}
