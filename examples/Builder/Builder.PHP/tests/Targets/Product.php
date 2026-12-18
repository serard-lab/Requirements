<?php

declare(strict_types=1);

namespace Builder\Tests\Targets;

use Builder\BuilderAttribute;

/**
 * Made without arguments, then given its properties: the default.
 */
#[BuilderAttribute]
class Product
{
    public ?string $name = null;

    public ?float $price = null;

    /**
     * @var list<string>|null
     */
    public ?array $tags = null;

    /**
     * @var array<string, int>|null
     */
    public ?array $scores = null;
}
