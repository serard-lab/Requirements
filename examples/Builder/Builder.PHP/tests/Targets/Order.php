<?php

declare(strict_types=1);

namespace Builder\Tests\Targets;

use Builder\BuilderAttribute;

/**
 * Collections of a class marked as a builder: the generated builder builds their items.
 */
#[BuilderAttribute]
class Order
{
    /**
     * @var list<OrderLine>|null
     */
    public ?array $lines = null;

    /**
     * @var array<string, OrderLine>|null
     */
    public ?array $extras = null;
}
