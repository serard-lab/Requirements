<?php

declare(strict_types=1);

namespace Builder;

/**
 * The errors of a build, by member.
 *
 * It compares member names with a comparer, by value unless another is given, as C#'s Dictionary compares with an
 * equality comparer. Reading, writing, removing and testing a key go through the comparer. PHP's arrays take no object
 * keys, so it keeps its entries in a list.
 *
 * @implements \IteratorAggregate<MemberName, list<\Throwable>>
 * @implements \ArrayAccess<MemberName, list<\Throwable>>
 */
class FailuresDictionary implements \IteratorAggregate, \Countable, \ArrayAccess
{
    /**
     * @var list<array{MemberName, list<\Throwable>}>
     */
    private array $entries = [];

    /**
     * @var \Closure(MemberName, MemberName): bool
     */
    private \Closure $comparer;

    /**
     * @param iterable<MemberName, list<\Throwable>> $dictionary
     * @param (callable(MemberName, MemberName): bool)|null $comparer
     */
    public function __construct(iterable $dictionary = [], ?callable $comparer = null)
    {
        $this->comparer = $comparer === null
            ? static fn(MemberName $first, MemberName $second): bool => $first == $second
            : $comparer(...);
        foreach ($dictionary as $key => $value) {
            $this[$key] = $value;
        }
    }

    /**
     * A dictionary with the entries of another.
     *
     * @param iterable<MemberName, list<\Throwable>> $dictionary
     */
    public static function withDictionary(iterable $dictionary): FailuresDictionary
    {
        return new self($dictionary);
    }

    /**
     * An empty dictionary that compares member names with a comparer.
     *
     * @param callable(MemberName, MemberName): bool $comparer
     */
    public static function withComparer(callable $comparer): FailuresDictionary
    {
        return new self([], $comparer);
    }

    /**
     * An empty dictionary. A PHP array has no capacity, so it is only a hint.
     */
    public static function withCapacity(int $capacity): FailuresDictionary
    {
        return new self();
    }

    /**
     * @param iterable<MemberName, list<\Throwable>> $dictionary
     * @param callable(MemberName, MemberName): bool $comparer
     */
    public static function withDictionaryAndComparer(iterable $dictionary, callable $comparer): FailuresDictionary
    {
        return new self($dictionary, $comparer);
    }

    /**
     * @param callable(MemberName, MemberName): bool $comparer
     */
    public static function withCapacityAndComparer(int $capacity, callable $comparer): FailuresDictionary
    {
        return new self([], $comparer);
    }

    /**
     * @return \Iterator<MemberName, list<\Throwable>>
     */
    public function getIterator(): \Iterator
    {
        foreach ($this->entries as [$key, $value]) {
            yield $key => $value;
        }
    }

    public function count(): int
    {
        return count($this->entries);
    }

    /**
     * @param MemberName $offset
     */
    public function offsetExists(mixed $offset): bool
    {
        return $this->find($offset) !== null;
    }

    /**
     * @param MemberName $offset
     * @return list<\Throwable>
     * @throws \OutOfBoundsException When no key equals the member name, as C# throws a KeyNotFoundException.
     */
    public function offsetGet(mixed $offset): mixed
    {
        $index = $this->find($offset) ?? throw new \OutOfBoundsException("No errors for {$offset}.");
        return $this->entries[$index][1];
    }

    /**
     * @param MemberName|null $offset
     * @param list<\Throwable> $value
     * @throws \InvalidArgumentException When no member name is given: a dictionary has no next key.
     */
    public function offsetSet(mixed $offset, mixed $value): void
    {
        if ($offset === null) {
            throw new \InvalidArgumentException('A failures dictionary needs a member name.');
        }
        $index = $this->find($offset);
        if ($index === null) {
            $this->entries[] = [$offset, $value];
        } else {
            $this->entries[$index][1] = $value;
        }
    }

    /**
     * @param MemberName $offset
     */
    public function offsetUnset(mixed $offset): void
    {
        $index = $this->find($offset);
        if ($index !== null) {
            array_splice($this->entries, $index, 1);
        }
    }

    /**
     * The index of the entry whose key equals a member name, or null.
     */
    private function find(MemberName $key): ?int
    {
        foreach ($this->entries as $index => [$known]) {
            if (($this->comparer)($known, $key)) {
                return $index;
            }
        }
        return null;
    }
}
