<?php

declare(strict_types=1);

namespace Builder;

/**
 * Collects the entries of a dictionary: the last value of a key wins.
 *
 * @template TKey of array-key
 * @template TValue
 */
class DictionaryBuilder
{
    /**
     * @var array<TKey, TValue>
     */
    private array $entries = [];

    /**
     * BUILDER:OP-DICTIONARY-WITH
     *
     * @param TKey $key
     * @param TValue $value
     */
    public function with(mixed $key, mixed $value): static
    {
        $this->entries[$key] = $value;
        return $this;
    }

    /**
     * BUILDER:OP-DICTIONARY-BUILD
     *
     * @return array<TKey, TValue>
     */
    public function build(): array
    {
        return $this->entries;
    }
}
