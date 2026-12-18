<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\Future;
use Builder\Reference;
use Builder\Requirements\Ids;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\ValidatedResult;

final class AcBuild005Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILD_005->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILD_005;
        $builder = new ProbeBuilder();
        $builder->onInstantiate = static fn(): Future => Future::complete(ValidatedResult::success(Reference::unresolved()));
        $built = $builder->buildAsync()->await();
        $message = $built->validationResult()?->errorMessage;
        S::expectThat($ac, $built->isFailure() && $message === 'Instantiate must return the provided reference or a resolved reference.');
        S::expectThat($ac, !$builder->reference()->isResolved());
    }
}
