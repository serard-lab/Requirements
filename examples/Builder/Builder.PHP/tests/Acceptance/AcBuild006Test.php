<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\Future;
use Builder\Requirements\Ids;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\ValidatedResult;
use Result\ValidationError;

final class AcBuild006Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILD_006->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILD_006;
        $builder = new ProbeBuilder();
        $builder->onInstantiate = static fn(): Future => Future::complete(ValidatedResult::failure(new ValidationError('instantiate failed', ['Name'])));
        $built = $builder->buildAsync()->await();
        $error = $built->validationResult();
        S::expectThat($ac, $built->isFailure() && $error?->errorMessage === 'instantiate failed' && $error->memberNames === ['Name']);
        S::expectThat($ac, !$builder->reference()->isResolved());
    }
}
