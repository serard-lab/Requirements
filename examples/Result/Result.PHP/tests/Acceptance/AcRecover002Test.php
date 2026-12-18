<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use Amp\Future;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;

final class AcRecover002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_RECOVER_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_RECOVER_002;
        foreach (S::KINDS as $t) {
            $recovery = static fn(array $errors): int|string => S::sample($t, count($errors) + 10);
            $recoveryAsync = static fn(array $errors): Future => S::later($recovery($errors));
            $typedRecovery = static fn(string $failure): int|string => S::sample($t, strlen($failure) + 10);
            $typedRecoveryAsync = static fn(string $failure): Future => S::later($typedRecovery($failure));
            foreach ([S::ok(S::sample($t)), S::failed()] as $validated) {
                S::expectThat($ac, $validated->recoverAsync($recoveryAsync)->await() == $validated->recover($recovery));
            }
            foreach ([S::typedOk(S::sample($t)), S::typedFailed('e')] as $typed) {
                S::expectThat($ac, $typed->recoverAsync($typedRecoveryAsync)->await() == $typed->recover($typedRecovery));
            }
        }
    }
}
