<?php

declare(strict_types=1);

namespace Builder\Tests;

use Builder\Tests\Targets\ProductBuilder;

/**
 * A product builder whose hooks reject a missing name, a negative price and empty tags.
 */
final class StrictProductBuilder extends ProductBuilder
{
    #[\Override]
    protected function validateName(?string $value): ?iterable
    {
        return $value === null ? [new \Exception('Name is required.')] : null;
    }

    #[\Override]
    protected function validatePrice(?float $value): ?iterable
    {
        return $value !== null && $value < 0
            ? [new \Exception('Price is negative.'), new \Exception('Prices start at 0.')]
            : null;
    }

    #[\Override]
    protected function validateTagsItem(string $item, int $index): ?iterable
    {
        return $item === '' ? [new \Exception("Tag {$index} is empty.")] : null;
    }
}
