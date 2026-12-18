<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\Future;
use Builder\Requirements\Ids;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use Builder\ValidationResult;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\ValidatedResult;

final class AcValid003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_VALID_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_VALID_003;
        $state = new \ArrayObject(['valid' => false]);
        $builder = new ProbeBuilder();
        $builder->onValidate = static fn(): Future => $state['valid']
            ? Future::complete(ValidatedResult::success(new ValidationResult()))
            : ProbeBuilder::invalid('not yet');
        S::expectThat($ac, $builder->buildAsync()->await()->isFailure());
        $state['valid'] = true;
        $built = $builder->buildAsync()->await();
        S::expectThat($ac, $built->isSuccess() && $built->valueOrThrow()->resolved() === 'made');
        S::expectThat($ac, $builder->validations() === 2 && $builder->instantiations() === 1);
    }
}
