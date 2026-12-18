<?php

declare(strict_types=1);

namespace BuilderGen;

/**
 * What a property holds: a value, a list of items, or a map of values by key. Its PHPDoc type says it, such as
 * list<string> or array<string, int>.
 */
final readonly class Shape
{
    /**
     * @param 'value'|'list'|'map' $kind
     */
    public function __construct(public string $kind, public ?string $item = null, public ?string $key = null) {}
}
