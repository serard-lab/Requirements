<?php

declare(strict_types=1);

namespace Result;

use Amp\Future;

use function Amp\async;

/**
 * A success with a value, or a failure with the errors that explain it.
 *
 * It never changes once made: every method returns a new result. == compares two results property by property, as C#
 * compares records. The type of the value is covariant, so a failure, whose value is never, is a result of any type.
 *
 * @template-covariant TResult
 */
final readonly class ValidatedResult implements IResult
{
    /**
     * @param TResult|null $value
     * @param list<ValidationError> $validationResults
     */
    private function __construct(private bool $isSuccess, private mixed $value, private array $validationResults) {}

    public function isSuccess(): bool
    {
        return $this->isSuccess;
    }

    /**
     * @return ValidatedResult<TResult>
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
     * The result with another value. The type of the value is covariant, so the result takes the type of the new value.
     *
     * @template TValue
     * @param TValue|null $value
     * @return ValidatedResult<TValue>
     */
    public function withValue(mixed $value): ValidatedResult
    {
        return new self($this->isSuccess, $value, $this->validationResults);
    }

    /**
     * @return list<ValidationError>
     */
    public function validationResults(): array
    {
        return $this->validationResults;
    }

    /**
     * @param list<ValidationError> $validationResults
     * @return ValidatedResult<TResult>
     */
    public function withValidationResults(array $validationResults): static
    {
        return clone($this, ['validationResults' => $validationResults]);
    }

    /**
     * The first error, if any.
     */
    public function validationResult(): ?ValidationError
    {
        return $this->validationResults[0] ?? null;
    }

    /**
     * RESULT:OP-VALUE-OR-THROW
     *
     * @return TResult
     * @throws \LogicException On a failure, which has no value. C# throws an InvalidOperationException.
     */
    public function valueOrThrow(): mixed
    {
        if (!$this->isSuccess) {
            throw new \LogicException('Cannot get value from a failed result.');
        }
        return $this->successValue();
    }

    /**
     * RESULT:OP-SUCCESS-VALIDATED
     *
     * @template TResult2
     * @param TResult2 $value
     * @return ValidatedResult<TResult2>
     */
    public static function success(mixed $value): ValidatedResult
    {
        return new self(true, $value, []);
    }

    /**
     * RESULT:OP-FAILURE-VALIDATED
     *
     * @return ValidatedResult<never>
     */
    public static function failure(ValidationError $validationResult): ValidatedResult
    {
        return self::failed([$validationResult]);
    }

    /**
     * RESULT:OP-MATCH
     *
     * @template TMatch
     * @param callable(TResult): TMatch $onSuccess
     * @param callable(list<ValidationError>): TMatch $onFailure
     * @return TMatch
     */
    public function match(callable $onSuccess, callable $onFailure): mixed
    {
        return $this->isSuccess ? $onSuccess($this->successValue()) : $onFailure($this->validationResults);
    }

    /**
     * RESULT:OP-MATCH-ASYNC
     *
     * @template TMatch
     * @param callable(TResult): Future<TMatch> $onSuccess
     * @param callable(list<ValidationError>): Future<TMatch> $onFailure
     * @return Future<TMatch>
     */
    public function matchAsync(callable $onSuccess, callable $onFailure): Future
    {
        return $this->match($onSuccess, $onFailure);
    }

    /**
     * RESULT:OP-MAP
     *
     * @template TOut
     * @param callable(TResult): TOut $mapper
     * @return ValidatedResult<TOut>
     */
    public function map(callable $mapper): ValidatedResult
    {
        return $this->isSuccess ? self::success($mapper($this->successValue())) : $this->passOn();
    }

    /**
     * RESULT:OP-BIND
     *
     * @template TOut
     * @param callable(TResult): ValidatedResult<TOut> $binder
     * @return ValidatedResult<TOut>
     */
    public function bind(callable $binder): ValidatedResult
    {
        return $this->isSuccess ? $binder($this->successValue()) : $this->passOn();
    }

    /**
     * RESULT:OP-THEN
     *
     * @template TOut
     * @param callable(TResult): ValidatedResult<TOut> $binder
     * @return ValidatedResult<TOut>
     */
    public function then(callable $binder): ValidatedResult
    {
        return $this->bind($binder);
    }

    /**
     * RESULT:OP-MAP-ASYNC
     *
     * @template TOut
     * @param callable(TResult): Future<TOut> $mapper
     * @return PendingValidatedResult<TOut>
     */
    public function mapAsync(callable $mapper): PendingValidatedResult
    {
        return new PendingValidatedResult(async(
            fn(): ValidatedResult => $this->isSuccess
                ? self::success($mapper($this->successValue())->await())
                : $this->passOn(),
        ));
    }

    /**
     * RESULT:OP-BIND-ASYNC
     *
     * @template TOut
     * @param callable(TResult): Future<ValidatedResult<TOut>> $binder
     * @return PendingValidatedResult<TOut>
     */
    public function bindAsync(callable $binder): PendingValidatedResult
    {
        return new PendingValidatedResult(async(
            fn(): ValidatedResult => $this->isSuccess ? $binder($this->successValue())->await() : $this->passOn(),
        ));
    }

    /**
     * RESULT:OP-THEN-ASYNC
     *
     * @template TOut
     * @param callable(TResult): Future<ValidatedResult<TOut>> $binder
     * @return PendingValidatedResult<TOut>
     */
    public function thenAsync(callable $binder): PendingValidatedResult
    {
        return $this->bindAsync($binder);
    }

    /**
     * RESULT:OP-RECOVER
     *
     * A failure with errors becomes a success with the value of the recovery. A success, and a failure without errors,
     * stay as they are: a failure always says why.
     *
     * @template TRecovered
     * @param callable(list<ValidationError>): TRecovered $recovery
     * @return ValidatedResult<TResult|TRecovered>
     */
    public function recover(callable $recovery): ValidatedResult
    {
        return $this->recoverable() ? self::success($recovery($this->validationResults)) : $this;
    }

    /**
     * RESULT:OP-RECOVER-ASYNC
     *
     * @template TRecovered
     * @param callable(list<ValidationError>): Future<TRecovered> $recovery
     * @return PendingValidatedResult<TResult|TRecovered>
     */
    public function recoverAsync(callable $recovery): PendingValidatedResult
    {
        return new PendingValidatedResult(async(
            fn(): ValidatedResult => $this->recoverable()
                ? self::success($recovery($this->validationResults)->await())
                : $this,
        ));
    }

    /**
     * RESULT:OP-TAP
     *
     * @param callable(TResult): void $action
     * @return ValidatedResult<TResult>
     */
    public function tap(callable $action): ValidatedResult
    {
        if ($this->isSuccess) {
            $action($this->successValue());
        }
        return $this;
    }

    /**
     * RESULT:OP-TAP-ASYNC
     *
     * @param callable(TResult): Future<null> $action
     * @return PendingValidatedResult<TResult>
     */
    public function tapAsync(callable $action): PendingValidatedResult
    {
        return new PendingValidatedResult(async(function () use ($action): ValidatedResult {
            if ($this->isSuccess) {
                $action($this->successValue())->await();
            }
            return $this;
        }));
    }

    /**
     * RESULT:OP-TAP-ERROR
     *
     * @param callable(list<ValidationError>): void $action
     * @return ValidatedResult<TResult>
     */
    public function tapError(callable $action): ValidatedResult
    {
        if (!$this->isSuccess) {
            $action($this->validationResults);
        }
        return $this;
    }

    /**
     * RESULT:OP-TAP-ERROR-ASYNC
     *
     * @param callable(list<ValidationError>): Future<null> $action
     * @return PendingValidatedResult<TResult>
     */
    public function tapErrorAsync(callable $action): PendingValidatedResult
    {
        return new PendingValidatedResult(async(function () use ($action): ValidatedResult {
            if (!$this->isSuccess) {
                $action($this->validationResults)->await();
            }
            return $this;
        }));
    }

    /**
     * RESULT:OP-ENSURE
     *
     * @param callable(TResult): bool $predicate
     * @param callable(): ValidationError $errorFactory
     * @return ValidatedResult<TResult>
     */
    public function ensure(callable $predicate, callable $errorFactory): ValidatedResult
    {
        return $this->ensureFromValue($predicate, static fn(): ValidationError => $errorFactory());
    }

    /**
     * RESULT:OP-ENSURE-FROM-VALUE
     *
     * @param callable(TResult): bool $predicate
     * @param callable(TResult): ValidationError $errorFactory
     * @return ValidatedResult<TResult>
     */
    public function ensureFromValue(callable $predicate, callable $errorFactory): ValidatedResult
    {
        if (!$this->isSuccess) {
            return $this;
        }
        $value = $this->successValue();
        return $predicate($value) ? $this : self::failure($errorFactory($value));
    }

    /**
     * RESULT:OP-VALUE-OR-DEFAULT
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
     * RESULT:OP-VALUE-OR-ELSE
     *
     * @template TFallback
     * @param callable(list<ValidationError>): TFallback $fallback
     * @return TResult|TFallback
     */
    public function valueOrElse(callable $fallback): mixed
    {
        return $this->isSuccess ? $this->successValue() : $fallback($this->validationResults);
    }

    /**
     * The value of a success, which may be null.
     *
     * @return TResult
     */
    private function successValue(): mixed
    {
        /** @var TResult $value */
        $value = $this->value;
        return $value;
    }

    /**
     * Only a failure with errors recovers: a failure always says why.
     */
    private function recoverable(): bool
    {
        return !$this->isSuccess && $this->validationResults !== [];
    }

    /**
     * The failure that a failure passes on, with its errors: it has no value, so it is a result of any type.
     *
     * @return ValidatedResult<never>
     */
    private function passOn(): ValidatedResult
    {
        return self::failed($this->validationResults);
    }

    /**
     * A failure with any number of errors.
     *
     * @param list<ValidationError> $validationResults
     * @return ValidatedResult<never>
     */
    private static function failed(array $validationResults): ValidatedResult
    {
        /** @var ValidatedResult<never> $failure */
        $failure = new self(false, null, $validationResults);
        return $failure;
    }
}
