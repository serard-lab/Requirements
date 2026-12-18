<?php

declare(strict_types=1);

namespace Builder\Tests\Targets;

use Builder\BuilderAttribute;

/**
 * Made by its factory, which takes the properties in their order.
 */
#[BuilderAttribute(instantiation: 'factory:of')]
class Money
{
    public function __construct(
        public ?int $amount = null,
        public ?string $currency = null,
        public private(set) bool $madeByFactory = false,
    ) {}

    public static function of(?int $amount, ?string $currency): Money
    {
        return new Money($amount, $currency, madeByFactory: true);
    }
}
