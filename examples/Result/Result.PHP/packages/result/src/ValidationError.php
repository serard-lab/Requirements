<?php

declare(strict_types=1);

namespace Result;

/**
 * A validation error: a message, and the members that it is about. It stands for .NET's DataAnnotations
 * ValidationResult, which PHP does not have.
 *
 * It keeps its own list of members, as C# copies the list that it is given: an iterator or an ArrayObject that changes
 * afterwards does not change the error.
 */
final readonly class ValidationError
{
    /**
     * @var list<string>
     */
    public array $memberNames;

    /**
     * @param iterable<string> $memberNames
     */
    public function __construct(public ?string $errorMessage, iterable $memberNames = [])
    {
        $this->memberNames = iterator_to_array($memberNames, false);
    }
}
