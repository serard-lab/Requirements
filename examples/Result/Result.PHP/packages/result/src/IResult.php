<?php

declare(strict_types=1);

namespace Result;

interface IResult
{
    public function isSuccess(): bool;

    public function isFailure(): bool;
}
