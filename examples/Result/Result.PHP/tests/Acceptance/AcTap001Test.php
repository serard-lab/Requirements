<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;

final class AcTap001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TAP_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_TAP_001;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            $seen = new Seen();
            $success = S::ok($value);
            S::expectThat($ac, $success->tap($seen->add(...)) === $success);
            $failure = S::failed();
            S::expectThat($ac, $failure->tap($seen->add(...)) === $failure);
            $typedSuccess = S::typedOk($value);
            S::expectThat($ac, $typedSuccess->tap($seen->add(...)) === $typedSuccess);
            $typedFailure = S::typedFailed('e');
            S::expectThat($ac, $typedFailure->tap($seen->add(...)) === $typedFailure);
            S::expectThat($ac, $seen->items === [$value, $value]);
        }
    }
}
