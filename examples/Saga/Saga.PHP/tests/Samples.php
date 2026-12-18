<?php

declare(strict_types=1);

namespace Saga\Tests;

use PHPUnit\Framework\Assert;
use Saga\OrderContext;
use Saga\OrderPlaced;
use Saga\OrderSaga;
use Saga\Requirements\Ids;
use Saga\StockReserved;

/**
 * What the tests of the criteria share, as the specification's OrderFixture.
 *
 * The messages are readonly classes, and == compares the class of two objects as well as their properties, so the
 * tests compare an answer with the message they expect, as C#'s records do.
 */
final class Samples
{
    /**
     * The order of every check.
     */
    public const string ORDER = 'O42';

    /**
     * The scopes of the specification: the retry switch off, "direct", and on, "retry". A check of a feature that
     * the switch controls, or that requires one of its states, runs in the scopes where it applies.
     *
     * @var list<bool>
     */
    public const array SCOPES = [false, true];

    /**
     * A new saga for the order, with the retry switch of the scope.
     */
    public static function create(bool $retry): OrderSaga
    {
        return new OrderSaga(new OrderContext(self::ORDER, $retry));
    }

    /**
     * A saga whose stock is reserved, and which waits for its first payment.
     */
    public static function awaitingPayment(bool $retry): OrderSaga
    {
        $saga = self::create($retry);
        $saga->handle(new OrderPlaced(self::ORDER, 'E1'));
        $saga->handle(new StockReserved(self::ORDER, 'E2'));
        return $saga;
    }

    /**
     * Fails the criterion's test, with its message, when a condition is false.
     */
    public static function expectThat(Ids $criterion, bool $condition): void
    {
        Assert::assertTrue($condition, $criterion->failure());
    }
}
