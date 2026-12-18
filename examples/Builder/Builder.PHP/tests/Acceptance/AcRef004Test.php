<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\DeferredFuture;
use Amp\Future;
use Builder\Reference;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

use function Amp\async;
use function Amp\Future\await as awaitAll;

final class AcRef004Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_REF_004->value)]
    public function check(): void
    {
        $ac = Ids::AC_REF_004;
        // PHP has no threads: in each of the 20 rounds, 32 fibers wait for the same start, then try to resolve the reference.
        for ($round = 0; $round < 20; $round++) {
            /** @var Reference<string> $reference */
            $reference = new Reference();
            /** @var DeferredFuture<null> $start */
            $start = new DeferredFuture();
            $attempt = static fn(int $index): Future => async(static function () use ($reference, $start, $index): ?string {
                $start->getFuture()->await();
                $value = "value-{$index}";
                return S::thrown(static fn(): mixed => $reference->resolve($value)) === null ? $value : null;
            });
            $attempts = array_map($attempt, range(0, 31));
            $start->complete();
            $winners = array_values(array_filter(awaitAll($attempts)));
            S::expectThat($ac, count($winners) === 1 && $reference->resolved() === $winners[0]);
        }
    }
}
