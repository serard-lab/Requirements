<?php

declare(strict_types=1);

namespace Builder\Tests\Targets;

use Builder\BuilderAttribute;

/**
 * Made by its constructor, which takes the properties in their order. A property with a private set is not the
 * builder's.
 */
#[BuilderAttribute(instantiation: 'ctor')]
class Point
{
    public private(set) bool $madeByConstructor;

    public function __construct(public ?int $x, public ?int $y)
    {
        $this->madeByConstructor = true;
    }
}
