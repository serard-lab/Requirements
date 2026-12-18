<?php

declare(strict_types=1);

namespace Builder;

/**
 * A handle on an object that may not exist yet.
 *
 * A builder hands it out before it builds, and resolves it once, with the object that it built. Other objects of a graph
 * keep the handle and read the object later. Two references are the same when they are the same handle: compare them
 * with ===, as C# compares classes.
 *
 * @template TClass
 */
final class Reference
{
    private bool $isResolved = false;

    /**
     * @var TClass|null
     */
    private mixed $referenced = null;

    /**
     * A resolved reference, as C#'s constructor with an object.
     *
     * @template TClass2
     * @param TClass2 $reference
     * @return Reference<TClass2>
     */
    public static function withReference(mixed $reference): Reference
    {
        /** @var Reference<TClass2> $resolved */
        $resolved = new self();
        return $resolved->resolve($reference);
    }

    public function isResolved(): bool
    {
        return $this->isResolved;
    }

    /**
     * BUILDER:OP-REFERENCE-UNRESOLVED
     *
     * @return Reference<never>
     */
    public static function unresolved(): Reference
    {
        /** @var Reference<never> $unresolved */
        $unresolved = new self();
        return $unresolved;
    }

    /**
     * BUILDER:OP-REFERENCE-RESOLVED-TO
     *
     * @template TClass2
     * @param TClass2 $reference
     * @return Reference<TClass2>
     */
    public static function resolvedTo(mixed $reference): Reference
    {
        return self::withReference($reference);
    }

    /**
     * BUILDER:OP-RESOLVE
     *
     * @param TClass $referenced
     * @return Reference<TClass>
     * @throws \TypeError When the object is null, as C# throws an ArgumentNullException.
     * @throws \LogicException When the reference is already resolved. C# throws an InvalidOperationException.
     */
    public function resolve(mixed $referenced): Reference
    {
        if ($referenced === null) {
            throw new \TypeError('The referenced object must not be null.');
        }
        if ($this->isResolved) {
            throw new \LogicException('Reference already resolved.');
        }
        $this->referenced = $referenced;
        $this->isResolved = true;
        return $this;
    }

    /**
     * The object, or null when the reference is not resolved. C#'s TryResolved returns it through an out parameter.
     *
     * @return TClass|null
     */
    public function tryResolved(): mixed
    {
        return $this->isResolved ? $this->referenced : null;
    }

    /**
     * BUILDER:OP-RESOLVED
     *
     * @return TClass
     * @throws ReferenceNotResolvedException When the reference is not resolved.
     */
    public function resolved(): mixed
    {
        if (!$this->isResolved) {
            throw new ReferenceNotResolvedException('Reference not resolved.');
        }
        /** @var TClass $referenced */
        $referenced = $this->referenced;
        return $referenced;
    }
}
