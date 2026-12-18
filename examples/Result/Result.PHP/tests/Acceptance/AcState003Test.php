<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\ValidatedResult;
use Result\ValidationError;

final class AcState003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_STATE_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_STATE_003;
        // The result keeps its own copy: what the caller changes afterwards, the result does not see. PHP copies arrays
        // already, so the check changes an ArrayObject.
        $members = new \ArrayObject(['Field']);
        $failure = ValidatedResult::failure(new ValidationError('err', $members));
        $members->append('Other');
        S::expectThat($ac, $failure->isFailure() && count($failure->validationResults()) === 1);
        S::expectThat($ac, $failure->validationResult() == new ValidationError('err', ['Field']));
        // A validation error without members is kept too.
        $bare = ValidatedResult::failure(new ValidationError('bare'));
        S::expectThat($ac, $bare->validationResult() == new ValidationError('bare', []));
    }
}
