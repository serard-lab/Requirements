<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\ProductBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_001;
        $builder = new ProductBuilder();
        S::expectThat($ac, $builder->withName('Pen')->withPrice(3) === $builder);
        $product = $builder->buildAsync()->await()->valueOrThrow()->resolved();
        S::expectThat($ac, $product->name === 'Pen' && $product->price === 3.0 && $product->tags === null && $product->scores === null);
        $empty = new ProductBuilder()->buildAsync()->await()->valueOrThrow()->resolved();
        S::expectThat($ac, $empty->name === null && $empty->price === null);
    }
}
