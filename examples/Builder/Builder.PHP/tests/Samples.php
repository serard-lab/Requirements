<?php

declare(strict_types=1);

namespace Builder\Tests;

use Builder\ListBuilder;
use Builder\NestedDictionaryBuilder;
use Builder\Requirements\Ids;
use PHPUnit\Framework\Assert;
use Result\ValidationError;

/**
 * What the tests of the criteria share: samples, the reading of errors, and the check itself.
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
     * A value of a kind, as Samples.Of in the specification: 42, or "value-42".
     *
     * @param Kind $kind
     */
    public static function sample(string $kind, int $number = 42): int|string
    {
        return $kind === 'int' ? $number : "value-{$number}";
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
     * The messages of a validation error, which joins them with "; ".
     *
     * @return list<string>
     */
    public static function messages(?ValidationError $error): array
    {
        return $error?->errorMessage === null ? [] : explode('; ', $error->errorMessage);
    }

    /**
     * @return list<string>
     */
    public static function members(?ValidationError $error): array
    {
        return $error->memberNames ?? [];
    }

    /**
     * The same strings, in any order: a validation does not order its members.
     *
     * @param iterable<string> $actual
     */
    public static function same(iterable $actual, string ...$expected): bool
    {
        $actual = iterator_to_array($actual, false);
        sort($actual);
        sort($expected);
        return $actual === $expected;
    }

    /**
     * The names of items, in their order.
     *
     * @param iterable<Item> $items
     * @return list<string>
     */
    public static function names(iterable $items): array
    {
        $names = [];
        foreach ($items as $item) {
            $names[] = $item->name;
        }
        return $names;
    }

    /**
     * A list builder of items, whose types PHP cannot infer from the class of the builders alone.
     *
     * @return ListBuilder<Item, ItemBuilder>
     */
    public static function itemList(): ListBuilder
    {
        /** @var ListBuilder<Item, ItemBuilder> $builder */
        $builder = new ListBuilder(ItemBuilder::class);
        return $builder;
    }

    /**
     * A dictionary builder of items by name.
     *
     * @return NestedDictionaryBuilder<string, Item, ItemBuilder>
     */
    public static function itemDictionary(): NestedDictionaryBuilder
    {
        /** @var NestedDictionaryBuilder<string, Item, ItemBuilder> $builder */
        $builder = new NestedDictionaryBuilder(ItemBuilder::class);
        return $builder;
    }
}
