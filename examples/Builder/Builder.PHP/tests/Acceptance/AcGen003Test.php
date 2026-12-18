<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\ListBuilder;
use Builder\NestedDictionaryBuilder;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\Order;
use Builder\Tests\Targets\OrderBuilder;
use Builder\Tests\Targets\OrderLine;
use Builder\Tests\Targets\OrderLineBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_003;
        $line = static function (string $sku, ?int $quantity = null): OrderLine {
            $made = new OrderLine();
            $made->sku = $sku;
            $made->quantity = $quantity;
            return $made;
        };
        $skus = static fn(Order $order): array => array_map(static fn(OrderLine $item): ?string => $item->sku, $order->lines ?? []);

        $given = $line('GIVEN', 5);
        $order = new OrderBuilder()
            ->withLine(static fn(OrderLineBuilder $item): OrderLineBuilder => $item->withSku('A')->withQuantity(1))
            ->withLine($given)
            ->withExtra('gift', static fn(OrderLineBuilder $item): OrderLineBuilder => $item->withSku('G'))
            ->buildAsync()
            ->await()
            ->valueOrThrow()
            ->resolved();
        // The given lines come before the built ones.
        S::expectThat($ac, $skus($order) === ['GIVEN', 'A'] && $order->lines !== null && $order->lines[0] === $given);
        S::expectThat($ac, $order->extras !== null && count($order->extras) === 1 && $order->extras['gift']->sku === 'G');

        // A bulk configuration replaces the lines added before it.
        $replaced = new OrderBuilder()
            ->withLine(static fn(OrderLineBuilder $item): OrderLineBuilder => $item->withSku('dropped'))
            ->withLines(static fn(ListBuilder $lines): ListBuilder => $lines
                ->addConfigured(static fn(OrderLineBuilder $item): OrderLineBuilder => $item->withSku('X'))
                ->add($line('Y')))
            ->withExtras(static fn(NestedDictionaryBuilder $extras): NestedDictionaryBuilder => $extras->with('k', $line('K')))
            ->buildAsync()
            ->await()
            ->valueOrThrow()
            ->resolved();
        S::expectThat($ac, $skus($replaced) === ['Y', 'X'] && $replaced->extras !== null && $replaced->extras['k']->sku === 'K');

        $lines = [$given];
        $kept = new OrderBuilder()->withLines($lines)->buildAsync()->await()->valueOrThrow()->resolved();
        S::expectThat($ac, $kept->lines === $lines);
    }
}
