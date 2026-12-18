<?php

declare(strict_types=1);

namespace Result\Tests;

use Amp\Future;

/**
 * What callbacks receive, in order. Its methods are the callbacks, which a check passes as first-class callables.
 */
final class Seen
{
    /**
     * @var list<mixed>
     */
    public array $items = [];

    public function add(mixed $value): void
    {
        $this->items[] = $value;
    }

    /**
     * @param array<mixed>|\Countable $values
     */
    public function count(array|\Countable $values): void
    {
        $this->items[] = count($values);
    }

    /**
     * @return Future<null>
     */
    public function addAsync(mixed $value): Future
    {
        $this->add($value);
        return Future::complete();
    }

    /**
     * @param array<mixed>|\Countable $values
     * @return Future<null>
     */
    public function countAsync(array|\Countable $values): Future
    {
        $this->count($values);
        return Future::complete();
    }
}
