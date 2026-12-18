<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\ValidationError;

final class AcEnsure001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_ENSURE_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_ENSURE_001;
        foreach (S::KINDS as $t) {
            $success = S::ok(S::sample($t));
            S::expectThat($ac, $success->ensure(static fn(): bool => true, static fn(): ValidationError => S::error(9)) === $success);
            S::expectThat($ac, $success->ensureFromValue(static fn(): bool => true, static fn(): ValidationError => S::error(9)) === $success);
        }
    }
}
