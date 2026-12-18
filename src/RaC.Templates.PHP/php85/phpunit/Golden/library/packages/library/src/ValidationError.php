<?php

declare(strict_types=1);

namespace Library;

final readonly class ValidationError
{
    /**
     * @param iterable<string> $memberNames
     */
    public function __construct(public ?string $errorMessage, public iterable $memberNames) {}
}
