<?php

declare(strict_types=1);

namespace Saga\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Saga\Requirements\Ids;

final class AcComp004Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_COMP_004->value)]
    public function check(): void
    {
        self::markTestSkipped('pending: latency measurements in the reference environment');
    }
}
