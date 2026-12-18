<?php

declare(strict_types=1);

namespace Saga\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Saga\Requirements\Ids;

final class AcComp006Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_COMP_006->value)]
    public function check(): void
    {
        self::markTestSkipped('pending: an independent model interpreter and a portable replay corpus');
    }
}
