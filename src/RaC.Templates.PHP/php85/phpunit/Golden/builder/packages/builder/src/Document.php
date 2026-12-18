<?php

declare(strict_types=1);

namespace Builder;

final readonly class Document
{
    /**
     * @param list<string> $sections
     */
    public function __construct(public string $title, public array $sections) {}
}
