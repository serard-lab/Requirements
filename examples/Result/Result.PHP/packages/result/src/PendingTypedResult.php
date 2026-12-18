<?php

declare(strict_types=1);

namespace Result;

use Amp\Cancellation;
use Amp\Future;

use function Amp\async;

/**
 * A typed result that is still being computed, as C#'s Task<Result<T, TError>>.
 *
 * Its methods chain steps without awaiting each one, and await gives the result. It never changes: every method
 * returns a new pending result. It holds an amphp Future, which completes once and gives its result to every await, as
 * a Task does.
 *
 * @template-covariant TResult
 * @template-covariant TError
 */
final readonly class PendingTypedResult
{
    /**
     * @param Future<TypedResult<TResult, TError>> $value
     */
    public function __construct(private Future $value) {}

    /**
     * RESULT:OP-MAP-TASK-TYPED
     *
     * @template TOut
     * @param callable(TResult): TOut $mapper
     * @return PendingTypedResult<TOut, TError>
     */
    public function mapAsync(callable $mapper): PendingTypedResult
    {
        return new self(async(fn(): TypedResult => $this->await()->map($mapper)));
    }

    /**
     * RESULT:OP-MAP-TASK-ASYNC-TYPED
     *
     * @template TOut
     * @param callable(TResult): Future<TOut> $mapper
     * @return PendingTypedResult<TOut, TError>
     */
    public function mapAwaitAsync(callable $mapper): PendingTypedResult
    {
        return new self(async(fn(): TypedResult => $this->await()->mapAsync($mapper)->await()));
    }

    /**
     * RESULT:OP-BIND-TASK-TYPED
     *
     * @template TOut
     * @template TError2
     * @param callable(TResult): TypedResult<TOut, TError2> $binder
     * @return PendingTypedResult<TOut, TError|TError2>
     */
    public function bindAsync(callable $binder): PendingTypedResult
    {
        return new self(async(fn(): TypedResult => $this->await()->bind($binder)));
    }

    /**
     * RESULT:OP-BIND-TASK-ASYNC-TYPED
     *
     * @template TOut
     * @template TError2
     * @param callable(TResult): Future<TypedResult<TOut, TError2>> $binder
     * @return PendingTypedResult<TOut, TError|TError2>
     */
    public function bindAwaitAsync(callable $binder): PendingTypedResult
    {
        return new self(async(fn(): TypedResult => $this->await()->bindAsync($binder)->await()));
    }

    /**
     * RESULT:OP-THEN-TASK-TYPED
     *
     * @template TOut
     * @template TError2
     * @param callable(TResult): TypedResult<TOut, TError2> $binder
     * @return PendingTypedResult<TOut, TError|TError2>
     */
    public function thenAsync(callable $binder): PendingTypedResult
    {
        return $this->bindAsync($binder);
    }

    /**
     * RESULT:OP-RECOVER-TASK-TYPED
     *
     * @template TRecovered
     * @param callable(TError): TRecovered $recovery
     * @return PendingTypedResult<TResult|TRecovered, TError>
     */
    public function recoverAsync(callable $recovery): PendingTypedResult
    {
        return new self(async(fn(): TypedResult => $this->await()->recover($recovery)));
    }

    /**
     * RESULT:OP-TAP-TASK-TYPED
     *
     * @param callable(TResult): void $action
     * @return PendingTypedResult<TResult, TError>
     */
    public function tapAsync(callable $action): PendingTypedResult
    {
        return new self(async(fn(): TypedResult => $this->await()->tap($action)));
    }

    /**
     * RESULT:OP-TAP-ERROR-TASK-TYPED
     *
     * @param callable(TError): void $action
     * @return PendingTypedResult<TResult, TError>
     */
    public function tapErrorAsync(callable $action): PendingTypedResult
    {
        return new self(async(fn(): TypedResult => $this->await()->tapError($action)));
    }

    /**
     * RESULT:OP-MATCH-TASK-TYPED
     *
     * @template TMatch
     * @param callable(TResult): TMatch $onSuccess
     * @param callable(TError): TMatch $onFailure
     * @return Future<TMatch>
     */
    public function matchAsync(callable $onSuccess, callable $onFailure): Future
    {
        return async(fn(): mixed => $this->await()->match($onSuccess, $onFailure));
    }

    /**
     * The result, once computed. A cancellation stops the wait, not the computation.
     *
     * @return TypedResult<TResult, TError>
     */
    public function await(?Cancellation $cancellation = null): TypedResult
    {
        return $this->value->await($cancellation);
    }
}
