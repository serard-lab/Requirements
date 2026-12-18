<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\ValidationResult;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcErrors001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_ERRORS_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_ERRORS_001;
        $validation = new ValidationResult();
        S::expectThat($ac, $validation->isSuccess());
        $error = $validation->toValidationError();
        S::expectThat($ac, $error->errorMessage === 'Validation failed.' && $error->memberNames === []);
    }
}
