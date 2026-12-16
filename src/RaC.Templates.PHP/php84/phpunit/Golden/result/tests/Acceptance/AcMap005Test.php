<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;

final class AcMap005Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_MAP_005->value)]
    public function check(): void
    {
        self::fail(Ids::AC_MAP_005->failure());
    }
}
