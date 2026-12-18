<?php

declare(strict_types=1);

namespace Builder;

/**
 * An object that was not built yet, where a built one is needed.
 */
class NotResolvedException extends \Exception
{
    public function __construct(string $message)
    {
        parent::__construct($message);
    }
}
