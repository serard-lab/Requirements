<?php

declare(strict_types=1);

namespace Builder;

/**
 * A reference that was read before it was resolved.
 */
class ReferenceNotResolvedException extends \Exception
{
    public function __construct(string $message)
    {
        parent::__construct($message);
    }
}
