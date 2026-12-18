<?php

declare(strict_types=1);

namespace Rac\Sample\Base;

/** A sample product that another one uses. */
final class Greeter
{
    public static function greet(string $name): string
    {
        return "Hello, {$name}";
    }
}
