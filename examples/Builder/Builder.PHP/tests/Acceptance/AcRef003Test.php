<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Reference;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcRef003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_REF_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_REF_003;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            foreach ([Reference::withReference($value), Reference::resolvedTo($value)] as $reference) {
                S::expectThat($ac, $reference->isResolved() && $reference->resolved() === $value);
                S::expectThat($ac, S::thrown(static fn(): mixed => $reference->resolve($value)) instanceof \LogicException);
            }
        }
    }
}
