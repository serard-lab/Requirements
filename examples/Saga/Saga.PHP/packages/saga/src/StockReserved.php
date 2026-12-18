<?php

declare(strict_types=1);

namespace Saga;

final readonly class StockReserved implements IEvent
{
    public function __construct(public string $orderId, public string $eventId) {}
}
