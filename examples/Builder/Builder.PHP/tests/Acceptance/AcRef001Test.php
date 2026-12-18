<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Reference;
use Builder\ReferenceNotResolvedException;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcRef001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_REF_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_REF_001;
        foreach (S::KINDS as $t) {
            /** @var list<Reference<int|string>> $references */
            $references = [new Reference(), Reference::unresolved()];
            foreach ($references as $reference) {
                S::expectThat($ac, !$reference->isResolved());
                S::expectThat($ac, $reference->tryResolved() === null);
                $caught = S::thrown($reference->resolved(...));
                S::expectThat($ac, $caught instanceof ReferenceNotResolvedException && $caught->getMessage() === 'Reference not resolved.');
            }
            // Each unresolved reference is another object, which nothing else shares.
            S::expectThat($ac, Reference::unresolved() !== Reference::unresolved());
        }
    }
}
