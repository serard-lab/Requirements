<?php

declare(strict_types=1);

namespace Builder;

use Amp\Cancellation;
use Amp\Future;

use function Amp\async;

/**
 * Builds a dictionary from values and from builders of its values.
 *
 * The last entry of a key wins, whatever its kind, and takes the place of a new key. A builder given for two keys builds
 * once. PHP checks no type argument, so the dictionary takes the class of its value builders, which withConfigured
 * makes. PHP's arrays take integer and string keys.
 *
 * @template TKey of array-key
 * @template TValue
 * @template TValueBuilder of AbstractBuilder<TValue>
 */
class NestedDictionaryBuilder
{
    /**
     * An entry holds a value, or a builder: [true, value] or [false, builder].
     *
     * @var array<TKey, array{true, TValue}|array{false, TValueBuilder}>
     */
    private array $entries = [];

    /**
     * @param class-string<TValueBuilder> $valueBuilderClass
     */
    public function __construct(private readonly string $valueBuilderClass) {}

    /**
     * BUILDER:OP-NESTED-DICTIONARY-WITH
     *
     * @param TKey $key
     * @param TValue $value
     */
    public function with(mixed $key, mixed $value): static
    {
        unset($this->entries[$key]);
        $this->entries[$key] = [true, $value];
        return $this;
    }

    /**
     * BUILDER:OP-NESTED-DICTIONARY-WITH-CONFIGURED
     *
     * @param TKey $key
     * @param callable(TValueBuilder): TValueBuilder $configure
     */
    public function withConfigured(mixed $key, callable $configure): static
    {
        return $this->withBuilder($key, $configure(new $this->valueBuilderClass()));
    }

    /**
     * BUILDER:OP-NESTED-DICTIONARY-WITH-BUILDER
     *
     * @param TKey $key
     * @param TValueBuilder $builder
     */
    public function withBuilder(mixed $key, AbstractBuilder $builder): static
    {
        unset($this->entries[$key]);
        $this->entries[$key] = [false, $builder];
        return $this;
    }

    /**
     * BUILDER:OP-NESTED-DICTIONARY-BUILD
     *
     * @return Future<array<TKey, TValue>>
     * @throws \LogicException When a builder fails, as ValueOrThrow does.
     * @throws ReferenceNotResolvedException When a builder that the visited objects hold is not built yet.
     */
    public function buildAsync(VisitedObjects $visitedObjects, ?Cancellation $cancellationToken = null): Future
    {
        return async(function () use ($visitedObjects, $cancellationToken): array {
            $built = [];
            foreach ($this->entries as $key => $entry) {
                $built[$key] = $entry[0]
                    ? $entry[1]
                    : $entry[1]->buildAsync($visitedObjects, $cancellationToken)->await()->valueOrThrow()->resolved();
            }
            return $built;
        });
    }
}
