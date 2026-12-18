<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;

final class AcTap003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TAP_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_TAP_003;
        foreach (S::KINDS as $t) {
            foreach ([S::ok(S::sample($t)), S::failed()] as $validated) {
                $now = new Seen();
                $later = new Seen();
                $expected = $validated->tap($now->add(...))->tapError($now->count(...));
                $actual = $validated->tapAsync($later->addAsync(...))->await()->tapErrorAsync($later->countAsync(...))->await();
                S::expectThat($ac, $actual == $expected && $now->items === $later->items);
            }
            foreach ([S::typedOk(S::sample($t)), S::typedFailed('e')] as $typed) {
                $now = new Seen();
                $later = new Seen();
                $expected = $typed->tap($now->add(...))->tapError($now->add(...));
                $actual = $typed->tapAsync($later->addAsync(...))->await()->tapErrorAsync($later->addAsync(...))->await();
                S::expectThat($ac, $actual == $expected && $now->items === $later->items);
            }
        }
    }
}
