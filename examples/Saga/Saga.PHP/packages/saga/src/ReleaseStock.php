<?php

declare(strict_types=1);

namespace Saga;

final readonly class ReleaseStock implements ICommand
{
    public function __construct(public string $orderId) {}
}
