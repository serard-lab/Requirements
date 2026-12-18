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

final class AcBuild004Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILD_004->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILD_004;
        $builder = new ProbeBuilder();
        $builder->onInstantiate = static fn(): Future => Future::complete(ValidatedResult::success(Reference::resolvedTo('from another reference')));
        $built = $builder->buildAsync()->await();
        S::expectThat($ac, $built->isSuccess() && $built->valueOrThrow() === $builder->reference());
        S::expectThat($ac, $builder->reference()->resolved() === 'from another reference');
    }
}
