<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Reference;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcRef002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_REF_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_REF_002;
        foreach (S::KINDS as $t) {
            /** @var Reference<int|string> $reference */
            $reference = new Reference();
            $value = S::sample($t, 1);
            S::expectThat($ac, $reference->resolve($value) === $reference);
            S::expectThat($ac, $reference->isResolved() && $reference->tryResolved() === $value);
            S::expectThat($ac, $reference->resolved() === $value);
            $again = S::thrown(static fn(): mixed => $reference->resolve(S::sample($t, 2)));
            S::expectThat($ac, $again instanceof \LogicException && $again->getMessage() === 'Reference already resolved.');
            S::expectThat($ac, $reference->resolved() === $value);
            // C#'s ArgumentNullException is a TypeError: a reference cannot hold null.
            /** @var Reference<int|string|null> $nullable */
            $nullable = new Reference();
            S::expectThat($ac, S::thrown(static fn(): mixed => $nullable->resolve(null)) instanceof \TypeError);
        }
    }
}
