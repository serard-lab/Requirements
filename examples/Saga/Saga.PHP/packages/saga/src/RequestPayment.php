<?php

declare(strict_types=1);

namespace Saga;

final readonly class RequestPayment implements ICommand
{
    public function __construct(public string $orderId, public int $attempt) {}
}
