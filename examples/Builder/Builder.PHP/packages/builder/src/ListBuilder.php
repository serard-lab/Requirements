<?php

declare(strict_types=1);

namespace Builder;

use Amp\Cancellation;
use Amp\Future;

use function Amp\async;

/**
 * Builds a list from values and from builders of its items: the values first, then the items that the builders build,
 * each in the order it came in.
 *
 * PHP checks no type argument, so the list takes the class of its builders, which addConfigured makes.
 *
 * @template T
 * @template TBuilder of AbstractBuilder<T>
 */
class ListBuilder
{
    /**
     * @var list<T>
     */
    private array $values = [];

    /**
     * @var list<TBuilder>
     */
    private array $builders = [];

    /**
     * @param class-string<TBuilder> $builderClass
     */
    public function __construct(private readonly string $builderClass) {}

    /**
     * BUILDER:OP-LIST-BUILDER-ADD
     *
     * @param T $value
     */
    public function add(mixed $value): static
    {
        $this->values[] = $value;
        return $this;
    }

    /**
     * BUILDER:OP-LIST-BUILDER-ADD-CONFIGURED
     *
     * @param callable(TBuilder): mixed $configure
     */
    public function addConfigured(callable $configure): static
    {
        $builder = new $this->builderClass();
        $configure($builder);
        return $this->addBuilder($builder);
    }

    /**
     * BUILDER:OP-LIST-BUILDER-ADD-BUILDER
     *
     * @param TBuilder $builder
     */
    public function addBuilder(AbstractBuilder $builder): static
    {
        $this->builders[] = $builder;
        return $this;
    }

    /**
     * BUILDER:OP-LIST-BUILDER-BUILD
     *
     * @return Future<list<T>>
     * @throws \LogicException When a builder fails, as ValueOrThrow does.
     * @throws ReferenceNotResolvedException When a builder that the visited objects hold is not built yet.
     */
    public function buildAsync(VisitedObjects $visitedObjects, ?Cancellation $cancellationToken = null): Future
    {
        return async(function () use ($visitedObjects, $cancellationToken): array {
            $items = $this->values;
            foreach ($this->builders as $builder) {
                $items[] = $builder->buildAsync($visitedObjects, $cancellationToken)->await()->valueOrThrow()->resolved();
            }
            return $items;
        });
    }
}
