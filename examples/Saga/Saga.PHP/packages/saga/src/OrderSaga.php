<?php

declare(strict_types=1);

namespace Saga;

/**
 * A single in-memory order session. The caller serializes delivery for each order.
 */
final class OrderSaga
{
    private readonly string $orderId;
    private bool $reserved = false;
    private int $attempt = 0;
    private bool $releasing = false;
    private bool $cancelled = false;

    public function __construct(private readonly OrderContext $context)
    {
        $this->orderId = $context->orderId;
    }

    public static function withOrderIdAndRetryEnabled(string $orderId, bool $retryEnabled): OrderSaga
    {
        return new self(new OrderContext($orderId, $retryEnabled));
    }

    /**
     * SAGA:OP-HANDLE
     *
     * C#'s switch on the type of the event, with guards, is a chain of instanceof tests: a match arm holds an
     * expression, and each case changes the state before it answers.
     */
    public function handle(IEvent $message): ?IMessage
    {
        $orderId = $this->orderId;
        if (
            $message instanceof OrderPlaced
            && $message->orderId === $orderId
            && !$this->reserved
        ) {
            $this->reserved = true;
            return new ReserveStock($orderId);
        }
        if (
            $message instanceof StockReserved
            && $message->orderId === $orderId
            && $this->reserved
            && $this->attempt === 0
        ) {
            $this->attempt = 1;
            return new RequestPayment($orderId, $this->attempt);
        }
        if (
            $message instanceof PaymentRejected
            && $message->orderId === $orderId
            && $this->attempt > 0
            && $message->attempt === $this->attempt
            && !$this->releasing
        ) {
            if ($this->context->paymentRetry && $this->attempt === 1) {
                return new RequestPayment($orderId, ++$this->attempt);
            }
            $this->releasing = true;
            return new ReleaseStock($orderId);
        }
        if (
            $message instanceof StockReleased
            && $message->orderId === $orderId
            && $this->releasing
            && !$this->cancelled
        ) {
            $this->cancelled = true;
            return new OrderCancelled($orderId);
        }
        return null;
    }
}
