<?php

declare(strict_types=1);

namespace Shapes;

/**
 * @template T
 * @implements INamed<T>
 */
final class Thing implements INamed
{
    // The state goes here.

    /**
     * @param T $item
     * @phpstan-ignore constructor.unusedParameter
     */
    public function __construct(mixed $item)
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @template T2
     * @param T2 $item
     * @return Thing<T2>
     */
    public static function withItemAndSizeAndRatio(mixed $item, int $size, ?float $ratio): Thing
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return T
     */
    public function item(): mixed
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return T|null
     */
    public function last(): mixed
    {
        throw new \LogicException('Not yet implemented');
    }

    public function size(): int
    {
        throw new \LogicException('Not yet implemented');
    }

    public function setSize(int $size): void
    {
        throw new \LogicException('Not yet implemented');
    }

    public function name(): string
    {
        throw new \LogicException('Not yet implemented');
    }

    public function nick(): ?string
    {
        throw new \LogicException('Not yet implemented');
    }

    public function setNick(?string $nick): void
    {
        throw new \LogicException('Not yet implemented');
    }

    public function rename(string $name): void
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param callable(T): bool $each
     * @return list<T>
     */
    public function visit(callable $each): array
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return T|null
     */
    public function find(string $name): mixed
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @param callable(T): (string|null) $key
     * @param callable(): void $done
     * @return list<string|null>|null
     */
    public function findWithKeyAndDone(callable $key, callable $done): ?array
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * SHAPES:OP-SEND
     */
    public function send(IMessage $message): ?IEvent
    {
        throw new \LogicException('Not yet implemented: SHAPES:OP-SEND');
    }

    public function link(ITagged $other, Color $type): ITagged
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @template U
     * @param U $first
     * @param list<U|null> $all
     */
    public static function make(mixed $first, array $all): Options
    {
        throw new \LogicException('Not yet implemented');
    }
}
