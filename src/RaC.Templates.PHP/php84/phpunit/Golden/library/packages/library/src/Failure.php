<?php

declare(strict_types=1);

namespace Library;

class Failure extends \Exception
{
    // The state goes here.

    /**
     * @phpstan-ignore constructor.unusedParameter
     */
    public function __construct(string $message)
    {
        throw new \LogicException('Not yet implemented');
    }
}
