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

final class AcValid002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_VALID_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_VALID_002;
        $builder = new ProbeBuilder();
        $builder->onValidate = static fn(): Future => Future::complete(ValidatedResult::failure(new ValidationError('validate step failed', ['Source'])));
        $built = $builder->buildAsync()->await();
        S::expectThat($ac, $built->isFailure() && S::messages($built->validationResult()) === ['validate step failed']);
        S::expectThat($ac, S::members($built->validationResult()) === ['Source'] && $builder->instantiations() === 0);
    }
}
