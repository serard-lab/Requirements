<?php

declare(strict_types=1);

namespace Rac\Sample\App;

use Rac\Sample\Base\Greeter;

/** A sample product that takes another one from the local registry. */
final class Welcome
{
    public static function to(string $name): string
    {
        return Greeter::greet($name) . '!';
    }
}
