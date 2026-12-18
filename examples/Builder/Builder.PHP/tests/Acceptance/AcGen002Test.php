<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\DictionaryBuilder;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\ProductBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_002;
        $product = new ProductBuilder()
            ->withTag('new')
            ->withTag('sale')
            ->withScore('math', 1)
            ->withScore('art', 2)
            ->withScore('math', 3)
            ->buildAsync()
            ->await()
            ->valueOrThrow()
            ->resolved();
        S::expectThat($ac, $product->tags === ['new', 'sale']);
        S::expectThat($ac, $product->scores === ['math' => 3, 'art' => 2]);

        // PHP's arrays are values: the given ones come back equal, as C#'s come back the same.
        $tags = ['kept'];
        $scores = ['kept' => 1];
        $given = new ProductBuilder()->withTags($tags)->withScores($scores)->buildAsync()->await()->valueOrThrow()->resolved();
        S::expectThat($ac, $given->tags === $tags && $given->scores === $scores);
        $configured = new ProductBuilder()
            ->withScores(static fn(DictionaryBuilder $entries): DictionaryBuilder => $entries->with('x', 9))
            ->buildAsync()
            ->await();
        S::expectThat($ac, $configured->valueOrThrow()->resolved()->scores === ['x' => 9]);
    }
}
