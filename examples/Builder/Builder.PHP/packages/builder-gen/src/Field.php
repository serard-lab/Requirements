<?php

declare(strict_types=1);

namespace BuilderGen;

/**
 * A property of a target that its builder sets: its name, its native type, which may be null in the builder, and the
 * PHPDoc type that says more, if any.
 */
final readonly class Field
{
    public function __construct(public string $name, public string $type, public ?string $docType, public Shape $shape) {}
}
