<?php

declare(strict_types=1);

namespace Builder;

/**
 * A member that a validation error is about: its name, and the class that declares it. == compares two member names by
 * value, as C# compares records.
 */
readonly class MemberName implements \Stringable
{
    /**
     * @param class-string $declaringType
     */
    public function __construct(public string $name, public string $declaringType) {}

    /**
     * The member as the errors name it: Class.name, with the short name of the class, as C#'s Type.Name.
     */
    public function __toString(): string
    {
        $separator = strrpos($this->declaringType, '\\');
        $class = $separator === false ? $this->declaringType : substr($this->declaringType, $separator + 1);
        return "{$class}.{$this->name}";
    }
}
