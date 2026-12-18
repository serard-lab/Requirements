<?php

declare(strict_types=1);

namespace Result;

use Amp\Cancellation;
use Amp\Future;

use function Amp\async;

/**
 * A validated result that is still being computed, as C#'s Task<Result<T>>.
 *
 * Its methods chain steps without awaiting each one, and await gives the result. It never changes: every method
 * returns a new pending result. It holds an amphp Future, which completes once and gives its result to every await, as
 * a Task does.
 *
 * @template-covariant TResult
 */
final readonly class PendingValidatedResult
{
    /**
     * @param Future<ValidatedResult<TResult>> $value
     */
    public function __construct(private Future $value) {}

    /**
     * RESULT:OP-MAP-TASK
     *
     * @template TOut
     * @param callable(TResult): TOut $mapper
     * @return PendingValidatedResult<TOut>
     */
    public function mapAsync(callable $mapper): PendingValidatedResult
    {
        return new self(async(fn(): ValidatedResult => $this->await()->map($mapper)));
    }

    /**
     * RESULT:OP-MAP-TASK-ASYNC
     *
     * @template TOut
     * @param callable(TResult): Future<TOut> $mapper
     * @return PendingValidatedResult<TOut>
     */
    public function mapAwaitAsync(callable $mapper): PendingValidatedResult
    {
        return new self(async(fn(): ValidatedResult => $this->await()->mapAsync($mapper)->await()));
    }

    /**
     * RESULT:OP-BIND-TASK
     *
     * @template TOut
     * @param callable(TResult): ValidatedResult<TOut> $binder
     * @return PendingValidatedResult<TOut>
     */
    public function bindAsync(callable $binder): PendingValidatedResult
    {
        return new self(async(fn(): ValidatedResult => $this->await()->bind($binder)));
    }

    /**
     * RESULT:OP-BIND-TASK-ASYNC
     *
     * @template TOut
     * @param callable(TResult): Future<ValidatedResult<TOut>> $binder
     * @return PendingValidatedResult<TOut>
     */
    public function bindAwaitAsync(callable $binder): PendingValidatedResult
    {
        return new self(async(fn(): ValidatedResult => $this->await()->bindAsync($binder)->await()));
    }

    /**
     * RESULT:OP-THEN-TASK
     *
     * @template TOut
     * @param callable(TResult): ValidatedResult<TOut> $binder
     * @return PendingValidatedResult<TOut>
     */
    public function thenAsync(callable $binder): PendingValidatedResult
    {
        return $this->bindAsync($binder);
    }

    /**
     * RESULT:OP-RECOVER-TASK
     *
     * @template TRecovered
     * @param callable(list<ValidationError>): TRecovered $recovery
     * @return PendingValidatedResult<TResult|TRecovered>
     */
    public function recoverAsync(callable $recovery): PendingValidatedResult
    {
        return new self(async(fn(): ValidatedResult => $this->await()->recover($recovery)));
    }

    /**
     * RESULT:OP-TAP-TASK
     *
     * @param callable(TResult): void $action
     * @return PendingValidatedResult<TResult>
     */
    public function tapAsync(callable $action): PendingValidatedResult
    {
        return new self(async(fn(): ValidatedResult => $this->await()->tap($action)));
    }

    /**
     * RESULT:OP-TAP-ERROR-TASK
     *
     * @param callable(list<ValidationError>): void $action
     * @return PendingValidatedResult<TResult>
     */
    public function tapErrorAsync(callable $action): PendingValidatedResult
    {
        return new self(async(fn(): ValidatedResult => $this->await()->tapError($action)));
    }

    /**
     * RESULT:OP-MATCH-TASK
     *
     * @template TMatch
     * @param callable(TResult): TMatch $onSuccess
     * @param callable(list<ValidationError>): TMatch $onFailure
     * @return Future<TMatch>
     */
    public function matchAsync(callable $onSuccess, callable $onFailure): Future
    {
        return async(fn(): mixed => $this->await()->match($onSuccess, $onFailure));
    }

    /**
     * The result, once computed. A cancellation stops the wait, not the computation.
     *
     * @return ValidatedResult<TResult>
     */
    public function await(?Cancellation $cancellation = null): ValidatedResult
    {
        return $this->value->await($cancellation);
    }
}
