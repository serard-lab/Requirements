<?php

declare(strict_types=1);

namespace Result;

use Amp\Future;

use function Amp\async;

/**
 * A success or a failure without a value.
 *
 * It also gathers the functions that make results of the other kinds. == compares two results by their state.
 */
final readonly class Result implements IResult
{
    private function __construct(private bool $isSuccess) {}

    public function isSuccess(): bool
    {
        return $this->isSuccess;
    }

    /**
     * @return Result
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
     * RESULT:OP-SUCCESS
     */
    public static function success(): Result
    {
        return new self(true);
    }

    /**
     * RESULT:OP-FAILURE
     */
    public static function failure(): Result
    {
        return new self(false);
    }

    /**
     * RESULT:OP-MATCH-PLAIN
     *
     * @template TMatch
     * @param callable(): TMatch $onSuccess
     * @param callable(): TMatch $onFailure
     * @return TMatch
     */
    public function match(callable $onSuccess, callable $onFailure): mixed
    {
        return $this->isSuccess ? $onSuccess() : $onFailure();
    }

    /**
     * RESULT:OP-MATCH-ASYNC-PLAIN
     *
     * @template TMatch
     * @param callable(): Future<TMatch> $onSuccess
     * @param callable(): Future<TMatch> $onFailure
     * @return Future<TMatch>
     */
    public function matchAsync(callable $onSuccess, callable $onFailure): Future
    {
        return $this->match($onSuccess, $onFailure);
    }

    /**
     * RESULT:OP-COMBINE-2
     *
     * @template T1
     * @template T2
     * @param ValidatedResult<T1> $r1
     * @param ValidatedResult<T2> $r2
     * @return ValidatedResult<array{T1, T2}>
     */
    public static function combine2(ValidatedResult $r1, ValidatedResult $r2): ValidatedResult
    {
        /** @var ValidatedResult<array{T1, T2}> $combined */
        $combined = self::combine([$r1, $r2]);
        return $combined;
    }

    /**
     * RESULT:OP-COMBINE-3
     *
     * @template T1
     * @template T2
     * @template T3
     * @param ValidatedResult<T1> $r1
     * @param ValidatedResult<T2> $r2
     * @param ValidatedResult<T3> $r3
     * @return ValidatedResult<array{T1, T2, T3}>
     */
    public static function combine3(ValidatedResult $r1, ValidatedResult $r2, ValidatedResult $r3): ValidatedResult
    {
        /** @var ValidatedResult<array{T1, T2, T3}> $combined */
        $combined = self::combine([$r1, $r2, $r3]);
        return $combined;
    }

    /**
     * RESULT:OP-COMBINE-4
     *
     * @template T1
     * @template T2
     * @template T3
     * @template T4
     * @param ValidatedResult<T1> $r1
     * @param ValidatedResult<T2> $r2
     * @param ValidatedResult<T3> $r3
     * @param ValidatedResult<T4> $r4
     * @return ValidatedResult<array{T1, T2, T3, T4}>
     */
    public static function combine4(ValidatedResult $r1, ValidatedResult $r2, ValidatedResult $r3, ValidatedResult $r4): ValidatedResult
    {
        /** @var ValidatedResult<array{T1, T2, T3, T4}> $combined */
        $combined = self::combine([$r1, $r2, $r3, $r4]);
        return $combined;
    }

    /**
     * RESULT:OP-COMBINE-5
     *
     * @template T1
     * @template T2
     * @template T3
     * @template T4
     * @template T5
     * @param ValidatedResult<T1> $r1
     * @param ValidatedResult<T2> $r2
     * @param ValidatedResult<T3> $r3
     * @param ValidatedResult<T4> $r4
     * @param ValidatedResult<T5> $r5
     * @return ValidatedResult<array{T1, T2, T3, T4, T5}>
     */
    public static function combine5(ValidatedResult $r1, ValidatedResult $r2, ValidatedResult $r3, ValidatedResult $r4, ValidatedResult $r5): ValidatedResult
    {
        /** @var ValidatedResult<array{T1, T2, T3, T4, T5}> $combined */
        $combined = self::combine([$r1, $r2, $r3, $r4, $r5]);
        return $combined;
    }

    /**
     * RESULT:OP-COMBINE-6
     *
     * @template T1
     * @template T2
     * @template T3
     * @template T4
     * @template T5
     * @template T6
     * @param ValidatedResult<T1> $r1
     * @param ValidatedResult<T2> $r2
     * @param ValidatedResult<T3> $r3
     * @param ValidatedResult<T4> $r4
     * @param ValidatedResult<T5> $r5
     * @param ValidatedResult<T6> $r6
     * @return ValidatedResult<array{T1, T2, T3, T4, T5, T6}>
     */
    public static function combine6(ValidatedResult $r1, ValidatedResult $r2, ValidatedResult $r3, ValidatedResult $r4, ValidatedResult $r5, ValidatedResult $r6): ValidatedResult
    {
        /** @var ValidatedResult<array{T1, T2, T3, T4, T5, T6}> $combined */
        $combined = self::combine([$r1, $r2, $r3, $r4, $r5, $r6]);
        return $combined;
    }

    /**
     * RESULT:OP-COMBINE-7
     *
     * @template T1
     * @template T2
     * @template T3
     * @template T4
     * @template T5
     * @template T6
     * @template T7
     * @param ValidatedResult<T1> $r1
     * @param ValidatedResult<T2> $r2
     * @param ValidatedResult<T3> $r3
     * @param ValidatedResult<T4> $r4
     * @param ValidatedResult<T5> $r5
     * @param ValidatedResult<T6> $r6
     * @param ValidatedResult<T7> $r7
     * @return ValidatedResult<array{T1, T2, T3, T4, T5, T6, T7}>
     */
    public static function combine7(ValidatedResult $r1, ValidatedResult $r2, ValidatedResult $r3, ValidatedResult $r4, ValidatedResult $r5, ValidatedResult $r6, ValidatedResult $r7): ValidatedResult
    {
        /** @var ValidatedResult<array{T1, T2, T3, T4, T5, T6, T7}> $combined */
        $combined = self::combine([$r1, $r2, $r3, $r4, $r5, $r6, $r7]);
        return $combined;
    }

    /**
     * RESULT:OP-FROM-TRY
     *
     * PHP checks no type argument, so the class of the expected error is given as a value. An error of that class, or
     * of a subclass, becomes a failure; any other error goes on to the caller unchanged.
     *
     * @template TResult
     * @template TError of \Throwable
     * @param class-string<TError> $errorClass
     * @param callable(): TResult $factory
     * @return TypedResult<TResult, TError>
     */
    public static function fromTry(string $errorClass, callable $factory): TypedResult
    {
        try {
            return TypedResult::success($factory());
        } catch (\Throwable $error) {
            if ($error instanceof $errorClass) {
                return TypedResult::failure($error);
            }
            throw $error;
        }
    }

    /**
     * RESULT:OP-FROM-TRY-ASYNC
     *
     * As fromTry, for an error that the factory or its Future throws.
     *
     * @template TResult
     * @template TError of \Throwable
     * @param class-string<TError> $errorClass
     * @param callable(): Future<TResult> $factory
     * @return Future<TypedResult<TResult, TError>>
     */
    public static function fromTryAsync(string $errorClass, callable $factory): Future
    {
        return async(static fn(): TypedResult => self::fromTry($errorClass, static fn(): mixed => $factory()->await()));
    }

    /**
     * A success with the values of every result when they all succeed, otherwise a failure with the errors of every
     * failed result, in order. The caller says which tuple the values make.
     *
     * @param list<ValidatedResult<mixed>> $results
     * @return ValidatedResult<list<mixed>>
     */
    private static function combine(array $results): ValidatedResult
    {
        $errors = [];
        $values = [];
        $succeeded = true;
        foreach ($results as $result) {
            $succeeded = $succeeded && $result->isSuccess();
            $values[] = $result->value();
            array_push($errors, ...$result->validationResults());
        }
        if ($succeeded) {
            return ValidatedResult::success($values);
        }
        // A failure may hold no error, so the first error of the failure is replaced with the whole list.
        return ValidatedResult::failure(new ValidationError(null))->withValidationResults($errors);
    }
}
