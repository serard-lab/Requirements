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

final class AcValid001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_VALID_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_VALID_001;
        $builder = new ProbeBuilder();
        $builder->onValidate = static fn(): Future => ProbeBuilder::invalid('too short', 'not a word');
        $built = $builder->buildAsync()->await();
        S::expectThat($ac, $built->isFailure() && $builder->instantiations() === 0 && !$builder->reference()->isResolved());
        // The messages of one member keep their order. A member is named by the short name of its class.
        S::expectThat($ac, S::messages($built->validationResult()) === ['too short', 'not a word']);
        S::expectThat($ac, S::members($built->validationResult()) === ['ProbeBuilder.name']);
    }
}
