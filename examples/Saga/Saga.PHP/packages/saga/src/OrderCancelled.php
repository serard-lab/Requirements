<?php

declare(strict_types=1);

namespace Saga;

final readonly class OrderCancelled implements IEvent
{
    public function __construct(public string $orderId) {}
}
