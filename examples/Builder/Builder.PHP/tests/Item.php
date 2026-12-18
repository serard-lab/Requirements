<?php

declare(strict_types=1);

namespace Builder\Tests;

/**
 * An item of the collections. The lists compare items by identity, so an equal item is another item.
 */
final readonly class Item
{
    public function __construct(public string $name) {}
}
