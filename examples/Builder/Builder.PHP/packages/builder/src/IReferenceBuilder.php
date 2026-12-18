<?php

declare(strict_types=1);

namespace Builder;

use Amp\Cancellation;
use Amp\Future;
use Result\ValidatedResult;

/**
 * @template TClass
 */
interface IReferenceBuilder extends IBuilder
{
    /**
     * @return Future<ValidatedResult<Reference<TClass>>>
     */
    public function buildAsync(?VisitedObjects $visitedObjects = null, ?Cancellation $cancellationToken = null): Future;

    /**
     * @return Reference<TClass>
     */
    public function reference(): Reference;
}
