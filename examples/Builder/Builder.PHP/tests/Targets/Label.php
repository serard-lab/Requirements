<?php

declare(strict_types=1);

namespace Builder\Tests\Targets;

use Builder\BuilderAttribute;

/**
 * Made as the subclass of its builder says.
 */
#[BuilderAttribute(instantiation: 'custom')]
class Label
{
    public ?string $text = null;
}
