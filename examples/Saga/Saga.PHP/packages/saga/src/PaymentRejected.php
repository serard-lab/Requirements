<?php

declare(strict_types=1);

namespace Saga;

final readonly class PaymentRejected implements IEvent
{
    public function __construct(public string $orderId, public string $eventId, public int $attempt) {}
}
