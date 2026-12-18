<?php

declare(strict_types=1);

namespace Builder;

use Amp\Cancellation;
use Amp\Future;
use Result\TypedResult;

/**
 * @template TResult
 * @template TError of \Throwable
 */
interface IResultBuilder extends IBuilder
{
    /**
     * @return Future<TypedResult<TResult, TError>>
     */
    public function buildResultAsync(?Cancellation $cancellationToken = null): Future;

    /**
     * @return Reference<TypedResult<TResult, TError>>
     */
    public function resultReference(): Reference;
}
