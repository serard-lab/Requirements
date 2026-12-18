<?php

declare(strict_types=1);

namespace Result\Tests;

use Amp\Future;
use PHPUnit\Framework\Assert;
use Result\PendingTypedResult;
use Result\PendingValidatedResult;
use Result\Requirements\Ids;
use Result\TypedResult;
use Result\ValidatedResult;
use Result\ValidationError;

/**
 * What the tests of the criteria share: samples, errors and the check itself.
 *
 * PHP checks no type argument, so a check whose values do not depend on the kinds runs once.
 *
 * @phpstan-type Kind 'int'|'string'
 */
final class Samples
{
    /**
     * The types that the generic checks run with. The specification names two: integers and text.
     */
    public const array KINDS = ['int', 'string'];

    /**
     * Fails the criterion's test, with its message, when a condition is false.
     */
    public static function expectThat(Ids $criterion, bool $condition): void
    {
        Assert::assertTrue($condition, $criterion->failure());
    }

    /**
     * Every pair of kinds, one per type parameter, as the specification's [Domain] gives them.
     *
     * @return list<array{Kind, Kind}>
     */
    public static function pairs(): array
    {
        $pairs = [];
        foreach (self::KINDS as $first) {
            foreach (self::KINDS as $second) {
                $pairs[] = [$first, $second];
            }
        }
        return $pairs;
    }

    /**
     * @return list<array{Kind, Kind, Kind}>
     */
    public static function triples(): array
    {
        $triples = [];
        foreach (self::pairs() as [$first, $second]) {
            foreach (self::KINDS as $third) {
                $triples[] = [$first, $second, $third];
            }
        }
        return $triples;
    }

    /**
     * A value of a kind, as Samples.Of in the specification: 42, or "value-42".
     *
     * @param Kind $kind
     */
    public static function sample(string $kind, int $number = 42): int|string
    {
        return $kind === 'int' ? $number : "value-{$number}";
    }

    /**
     * A validation error: "error-1" about Member1.
     */
    public static function error(int $number = 1): ValidationError
    {
        return new ValidationError("error-{$number}", ["Member{$number}"]);
    }

    /**
     * The length of a value's text, which the specification's mappers use: x.ToString().Length.
     */
    public static function length(int|string $value): int
    {
        return strlen((string) $value);
    }

    /**
     * What an action throws, or null when it returns.
     *
     * @param callable(): mixed $action
     */
    public static function thrown(callable $action): ?\Throwable
    {
        try {
            $action();
        } catch (\Throwable $caught) {
            return $caught;
        }
        return null;
    }

    /**
     * A validated success.
     *
     * @return ValidatedResult<int|string>
     */
    public static function ok(int|string $value): ValidatedResult
    {
        return ValidatedResult::success($value);
    }

    /**
     * A validated failure with one error: error(number).
     *
     * @return ValidatedResult<int|string>
     */
    public static function failed(int $number = 1): ValidatedResult
    {
        return ValidatedResult::failure(self::error($number));
    }

    /**
     * A typed success, whose errors would be text.
     *
     * @return TypedResult<int|string, string>
     */
    public static function typedOk(int|string $value): TypedResult
    {
        return TypedResult::success($value);
    }

    /**
     * A typed failure with an error.
     *
     * @template E
     * @param E $error
     * @return TypedResult<int|string, E>
     */
    public static function typedFailed(mixed $error): TypedResult
    {
        return TypedResult::failure($error);
    }

    /**
     * A value, once awaited.
     *
     * @template T
     * @param T $value
     * @return Future<T>
     */
    public static function later(mixed $value): Future
    {
        return Future::complete($value);
    }

    /**
     * A pending result that gives a result once awaited.
     *
     * @param ValidatedResult<int|string> $result
     * @return PendingValidatedResult<int|string>
     */
    public static function pendingValidated(ValidatedResult $result): PendingValidatedResult
    {
        return new PendingValidatedResult(self::later($result));
    }

    /**
     * A pending typed result that gives a result once awaited.
     *
     * @param TypedResult<int|string, string> $result
     * @return PendingTypedResult<int|string, string>
     */
    public static function pendingTyped(TypedResult $result): PendingTypedResult
    {
        return new PendingTypedResult(self::later($result));
    }
}
