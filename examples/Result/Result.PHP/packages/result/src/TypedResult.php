<?php

declare(strict_types=1);

namespace Result;

use Amp\Future;

use function Amp\async;

/**
 * A success with a value, or a failure with an error of a type that the caller chooses.
 *
 * It never changes once made: every method returns a new result. == compares two results property by property, as C#
 * compares records. Both types are covariant, so a success, whose error is never, and a failure, whose value is never,
 * are results of any type.
 *
 * @template-covariant TResult
 * @template-covariant TError
 */
final readonly class TypedResult implements IResult
{
    /**
     * @param TResult|null $value
     * @param TError|null $error
     */
    private function __construct(private bool $isSuccess, private mixed $value, private mixed $error) {}

    public function isSuccess(): bool
    {
        return $this->isSuccess;
    }

    /**
     * @return TypedResult<TResult, TError>
     */
    public function withIsSuccess(bool $isSuccess): static
    {
        return clone($this, ['isSuccess' => $isSuccess]);
    }

    public function isFailure(): bool
    {
        return !$this->isSuccess;
    }

    /**
     * @return TResult|null
     */
    public function value(): mixed
    {
        return $this->value;
    }

    /**
     * The result with another value, whose type it takes.
     *
     * @template TValue
     * @param TValue|null $value
     * @return TypedResult<TValue, TError>
     */
    public function withValue(mixed $value): TypedResult
    {
        return new self($this->isSuccess, $value, $this->error);
    }

    /**
     * @return TError|null
     */
    public function error(): mixed
    {
        return $this->error;
    }

    /**
     * The result with another error, whose type it takes.
     *
     * @template TError2
     * @param TError2|null $error
     * @return TypedResult<TResult, TError2>
     */
    public function withError(mixed $error): TypedResult
    {
        return new self($this->isSuccess, $this->value, $error);
    }

    /**
     * RESULT:OP-VALUE-OR-THROW-TYPED
     *
     * @return TResult
     * @throws \LogicException On a failure, with the error in its message. C# throws an InvalidOperationException.
     */
    public function valueOrThrow(): mixed
    {
        if (!$this->isSuccess) {
            throw new \LogicException('Cannot get value from a failed result: ' . self::describe($this->error));
        }
        return $this->successValue();
    }

    /**
     * RESULT:OP-SUCCESS-TYPED
     *
     * @template TResult2
     * @param TResult2 $value
     * @return TypedResult<TResult2, never>
     */
    public static function success(mixed $value): TypedResult
    {
        /** @var TypedResult<TResult2, never> $success */
        $success = new self(true, $value, null);
        return $success;
    }

    /**
     * RESULT:OP-FAILURE-TYPED
     *
     * @template TError2
     * @param TError2 $error
     * @return TypedResult<never, TError2>
     */
    public static function failure(mixed $error): TypedResult
    {
        /** @var TypedResult<never, TError2> $failure */
        $failure = new self(false, null, $error);
        return $failure;
    }

    /**
     * RESULT:OP-MATCH-TYPED
     *
     * @template TMatch
     * @param callable(TResult): TMatch $onSuccess
     * @param callable(TError): TMatch $onFailure
     * @return TMatch
     */
    public function match(callable $onSuccess, callable $onFailure): mixed
    {
        return $this->isSuccess ? $onSuccess($this->successValue()) : $onFailure($this->failureError());
    }

    /**
     * RESULT:OP-MATCH-ASYNC-TYPED
     *
     * @template TMatch
     * @param callable(TResult): Future<TMatch> $onSuccess
     * @param callable(TError): Future<TMatch> $onFailure
     * @return Future<TMatch>
     */
    public function matchAsync(callable $onSuccess, callable $onFailure): Future
    {
        return $this->match($onSuccess, $onFailure);
    }

    /**
     * RESULT:OP-MAP-TYPED
     *
     * @template TOut
     * @param callable(TResult): TOut $mapper
     * @return TypedResult<TOut, TError>
     */
    public function map(callable $mapper): TypedResult
    {
        return $this->isSuccess ? self::success($mapper($this->successValue())) : $this->passOn();
    }

    /**
     * RESULT:OP-BIND-TYPED
     *
     * @template TOut
     * @template TError2
     * @param callable(TResult): TypedResult<TOut, TError2> $binder
     * @return TypedResult<TOut, TError|TError2>
     */
    public function bind(callable $binder): TypedResult
    {
        return $this->isSuccess ? $binder($this->successValue()) : $this->passOn();
    }

    /**
     * RESULT:OP-THEN-TYPED
     *
     * @template TOut
     * @template TError2
     * @param callable(TResult): TypedResult<TOut, TError2> $binder
     * @return TypedResult<TOut, TError|TError2>
     */
    public function then(callable $binder): TypedResult
    {
        return $this->bind($binder);
    }

    /**
     * RESULT:OP-MAP-ASYNC-TYPED
     *
     * @template TOut
     * @param callable(TResult): Future<TOut> $mapper
     * @return PendingTypedResult<TOut, TError>
     */
    public function mapAsync(callable $mapper): PendingTypedResult
    {
        return new PendingTypedResult(async(
            fn(): TypedResult => $this->isSuccess
                ? self::success($mapper($this->successValue())->await())
                : $this->passOn(),
        ));
    }

    /**
     * RESULT:OP-BIND-ASYNC-TYPED
     *
     * @template TOut
     * @template TError2
     * @param callable(TResult): Future<TypedResult<TOut, TError2>> $binder
     * @return PendingTypedResult<TOut, TError|TError2>
     */
    public function bindAsync(callable $binder): PendingTypedResult
    {
        return new PendingTypedResult(async(
            fn(): TypedResult => $this->isSuccess ? $binder($this->successValue())->await() : $this->passOn(),
        ));
    }

    /**
     * RESULT:OP-THEN-ASYNC-TYPED
     *
     * @template TOut
     * @template TError2
     * @param callable(TResult): Future<TypedResult<TOut, TError2>> $binder
     * @return PendingTypedResult<TOut, TError|TError2>
     */
    public function thenAsync(callable $binder): PendingTypedResult
    {
        return $this->bindAsync($binder);
    }

    /**
     * RESULT:OP-RECOVER-TYPED
     *
     * @template TRecovered
     * @param callable(TError): TRecovered $recovery
     * @return TypedResult<TResult|TRecovered, TError>
     */
    public function recover(callable $recovery): TypedResult
    {
        return $this->isSuccess ? $this : self::success($recovery($this->failureError()));
    }

    /**
     * RESULT:OP-RECOVER-ASYNC-TYPED
     *
     * @template TRecovered
     * @param callable(TError): Future<TRecovered> $recovery
     * @return PendingTypedResult<TResult|TRecovered, TError>
     */
    public function recoverAsync(callable $recovery): PendingTypedResult
    {
        return new PendingTypedResult(async(
            fn(): TypedResult => $this->isSuccess
                ? $this
                : self::success($recovery($this->failureError())->await()),
        ));
    }

    /**
     * RESULT:OP-TAP-TYPED
     *
     * @param callable(TResult): void $action
     * @return TypedResult<TResult, TError>
     */
    public function tap(callable $action): TypedResult
    {
        if ($this->isSuccess) {
            $action($this->successValue());
        }
        return $this;
    }

    /**
     * RESULT:OP-TAP-ASYNC-TYPED
     *
     * @param callable(TResult): Future<null> $action
     * @return PendingTypedResult<TResult, TError>
     */
    public function tapAsync(callable $action): PendingTypedResult
    {
        return new PendingTypedResult(async(function () use ($action): TypedResult {
            if ($this->isSuccess) {
                $action($this->successValue())->await();
            }
            return $this;
        }));
    }

    /**
     * RESULT:OP-TAP-ERROR-TYPED
     *
     * @param callable(TError): void $action
     * @return TypedResult<TResult, TError>
     */
    public function tapError(callable $action): TypedResult
    {
        if (!$this->isSuccess) {
            $action($this->failureError());
        }
        return $this;
    }

    /**
     * RESULT:OP-TAP-ERROR-ASYNC-TYPED
     *
     * @param callable(TError): Future<null> $action
     * @return PendingTypedResult<TResult, TError>
     */
    public function tapErrorAsync(callable $action): PendingTypedResult
    {
        return new PendingTypedResult(async(function () use ($action): TypedResult {
            if (!$this->isSuccess) {
                $action($this->failureError())->await();
            }
            return $this;
        }));
    }

    /**
     * RESULT:OP-VALUE-OR-DEFAULT-TYPED
     *
     * @template TFallback
     * @param TFallback $fallback
     * @return TResult|TFallback
     */
    public function valueOrDefault(mixed $fallback): mixed
    {
        return $this->isSuccess ? $this->successValue() : $fallback;
    }

    /**
     * RESULT:OP-VALUE-OR-ELSE-TYPED
     *
     * @template TFallback
     * @param callable(TError): TFallback $fallback
     * @return TResult|TFallback
     */
    public function valueOrElse(callable $fallback): mixed
    {
        return $this->isSuccess ? $this->successValue() : $fallback($this->failureError());
    }

    /**
     * @return TResult
     */
    private function successValue(): mixed
    {
        /** @var TResult $value */
        $value = $this->value;
        return $value;
    }

    /**
     * @return TError
     */
    private function failureError(): mixed
    {
        /** @var TError $error */
        $error = $this->error;
        return $error;
    }

    /**
     * The failure that a failure passes on, with its error: it has no value, so it is a result of any type.
     *
     * @return TypedResult<never, TError>
     */
    private function passOn(): TypedResult
    {
        return self::failure($this->failureError());
    }

    /**
     * The text of an error, for a message: an exception gives its message.
     */
    private static function describe(mixed $error): string
    {
        return match (true) {
            $error instanceof \Throwable => $error->getMessage(),
            is_scalar($error), $error instanceof \Stringable => (string) $error,
            default => get_debug_type($error),
        };
    }
}
