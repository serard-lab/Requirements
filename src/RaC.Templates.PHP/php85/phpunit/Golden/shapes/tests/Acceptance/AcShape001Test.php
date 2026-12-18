<?php

declare(strict_types=1);

namespace Shapes\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Shapes\Requirements\Ids;

final class AcShape001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_SHAPE_001->value)]
    public function check(): void
    {
        self::fail(Ids::AC_SHAPE_001->failure());
    }
}
