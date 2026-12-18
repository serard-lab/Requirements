<?php

declare(strict_types=1);

namespace Library;

/**
 * @template T
 */
final class PendingParcel
{
    // The state goes here.

    /**
     * @param \Amp\Future<Parcel<T>> $value
     * @phpstan-ignore constructor.unusedParameter
     */
    public function __construct(\Amp\Future $value)
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * LIBRARY:OP-OPEN
     *
     * @return \Amp\Future<T>
     */
    public function openAsync(): \Amp\Future
    {
        throw new \LogicException('Not yet implemented: LIBRARY:OP-OPEN');
    }

    /**
     * @return Parcel<T>
     */
    public function await(?\Amp\Cancellation $cancellation = null): Parcel
    {
        throw new \LogicException('Not yet implemented');
    }
}
