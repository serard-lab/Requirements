<?php

declare(strict_types=1);

namespace Builder\Tests\Targets;

use Builder\BuilderAttribute;

/**
 * Built in typed mode: its failures are an InvalidOperation.
 */
#[BuilderAttribute(exception: InvalidOperation::class)]
class Account
{
    public ?string $owner = null;
}
