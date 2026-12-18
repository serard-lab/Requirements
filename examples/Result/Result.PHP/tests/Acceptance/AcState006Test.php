<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use Amp\Future;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\ValidatedResult;
use Result\ValidationError;

use function Amp\Future\await as awaitAll;
use function Amp\async;
use function Amp\delay;

final class AcState006Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_STATE_006->value)]
    public function check(): void
    {
        $ac = Ids::AC_STATE_006;
        // PHP runs one thread: the 500 readers are fibers, which interleave, and share one success and one failure.
        $success = ValidatedResult::success('hello');
        $failure = ValidatedResult::failure(new ValidationError('err', ['Field']));
        $read = static function () use ($success, $failure): array {
            delay(0);
            return [
                $success->valueOrThrow(),
                count($failure->validationResults()),
                $success->match(static fn(): int => 1, static fn(): int => 2),
            ];
        };
        $reads = awaitAll(array_map(static fn(int $_): Future => async($read), range(1, 500)));
        foreach ($reads as $result) {
            S::expectThat($ac, $result === ['hello', 1, 1]);
        }
    }
}
