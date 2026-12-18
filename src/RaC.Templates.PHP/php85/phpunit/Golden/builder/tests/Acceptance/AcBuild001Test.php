<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Builder\Requirements\Ids;

final class AcBuild001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILD_001->value)]
    public function check(): void
    {
        self::fail(Ids::AC_BUILD_001->failure());
    }
}
