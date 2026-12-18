<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\Future;
use Builder\MemberName;
use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\Samples as S;
use Builder\ValidationResult;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

use function Amp\async;
use function Amp\delay;
use function Amp\Future\await as awaitAll;

final class AcErrors005Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_ERRORS_005->value)]
    public function check(): void
    {
        $ac = Ids::AC_ERRORS_005;
        // PHP has no threads: 8 fibers add the 400 errors, and each gives way to the others after each error.
        $validation = new ValidationResult();
        $add = static fn(int $member): Future => async(static function () use ($validation, $member): void {
            for ($error = 0; $error < 50; $error++) {
                $validation->addError(new MemberName("m{$member}", Item::class), new \Exception("{$member}-{$error}"));
                delay(0);
            }
        });
        awaitAll(array_map($add, range(0, 7)));
        $merged = $validation->toValidationError();
        $expected = [];
        foreach (range(0, 7) as $member) {
            foreach (range(0, 49) as $error) {
                $expected[] = "{$member}-{$error}";
            }
        }
        S::expectThat($ac, S::same(S::messages($merged), ...$expected));
        S::expectThat($ac, S::same(S::members($merged), ...array_map(static fn(int $member): string => "Item.m{$member}", range(0, 7))));
    }
}
