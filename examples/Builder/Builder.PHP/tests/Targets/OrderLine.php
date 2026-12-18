<?php

declare(strict_types=1);

namespace Builder\Tests\Targets;

use Builder\BuilderAttribute;

/**
 * An item of an order, which has a generated builder of its own.
 */
#[BuilderAttribute]
class OrderLine
{
    public ?string $sku = null;

    public ?int $quantity = null;
}
