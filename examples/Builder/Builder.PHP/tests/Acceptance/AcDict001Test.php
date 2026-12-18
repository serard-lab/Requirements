<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\DictionaryBuilder;
use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcDict001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_DICT_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_DICT_001;
        /** @var DictionaryBuilder<string, int> $empty */
        $empty = new DictionaryBuilder();
        S::expectThat($ac, $empty->build() === []);
        /** @var DictionaryBuilder<string, int> $builder */
        $builder = new DictionaryBuilder();
        S::expectThat($ac, $builder->with('a', 1)->with('b', 2)->with('a', 3) === $builder);
        S::expectThat($ac, $builder->build() === ['a' => 3, 'b' => 2]);
    }
}
