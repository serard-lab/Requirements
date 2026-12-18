<?php

declare(strict_types=1);

namespace Builder\Tests;

use Amp\Cancellation;
use Amp\Future;
use Builder\Tests\Targets\AccountBuilder;
use Result\TypedResult;

/**
 * The typed instantiation, which builder-gen leaves to the developer, with a hook that requires an owner.
 */
final class StrictAccountBuilder extends AccountBuilder
{
    #[\Override]
    protected function instantiateAsync(?Cancellation $cancellationToken = null): Future
    {
        return Future::complete(TypedResult::success($this->createInstance()));
    }

    #[\Override]
    protected function validateOwner(?string $value): ?iterable
    {
        return $value === null ? [new \Exception('Owner is required.')] : null;
    }
}
