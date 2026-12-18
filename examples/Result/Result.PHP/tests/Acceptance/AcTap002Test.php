<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;

final class AcTap002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TAP_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_TAP_002;
        foreach (S::KINDS as $t) {
            $seen = new Seen();
            $failure = S::failed();
            S::expectThat($ac, $failure->tapError($seen->add(...)) === $failure);
            $success = S::ok(S::sample($t));
            S::expectThat($ac, $success->tapError($seen->add(...)) === $success);
            S::expectThat($ac, $seen->items == [[S::error()]]);

            $typedSeen = new Seen();
            $typedFailure = S::typedFailed('e');
            S::expectThat($ac, $typedFailure->tapError($typedSeen->add(...)) === $typedFailure);
            $typedSuccess = S::typedOk(S::sample($t));
            S::expectThat($ac, $typedSuccess->tapError($typedSeen->add(...)) === $typedSuccess);
            S::expectThat($ac, $typedSeen->items === ['e']);
        }
    }
}
