<?php

declare(strict_types=1);

namespace Library\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Library\Requirements\Ids;

final class AcLibrary001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_LIBRARY_001->value)]
    public function check(): void
    {
        self::fail(Ids::AC_LIBRARY_001->failure());
    }
}
