<?php

declare(strict_types=1);

namespace Saga;

final readonly class OrderContext
{
    public function __construct(public string $orderId, public bool $paymentRetry) {}
}
