<?php

declare(strict_types=1);

namespace Builder;

/**
 * The objects that a build of a graph has met: a builder that meets itself again returns its reference instead of
 * building twice. Objects compare by identity, other values with ===.
 */
final class VisitedObjects
{
    /**
     * @var \SplObjectStorage<object, IBuilder>
     */
    private \SplObjectStorage $objects;

    /**
     * @var list<mixed>
     */
    private array $values = [];

    public function __construct()
    {
        $this->objects = new \SplObjectStorage();
    }

    /**
     * BUILDER:OP-IS-VISITED
     *
     * Whether the object was met before. The first call with an object records it, with the builder that met it, and
     * returns false. Null is never visited.
     *
     * @phpstan-impure
     */
    public function isVisited(mixed $obj, IBuilder $builder): bool
    {
        if ($obj === null) {
            return false;
        }
        if (is_object($obj)) {
            if ($this->objects->offsetExists($obj)) {
                return true;
            }
            $this->objects->offsetSet($obj, $builder);
            return false;
        }
        if (in_array($obj, $this->values, true)) {
            return true;
        }
        $this->values[] = $obj;
        return false;
    }
}
