<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\LabelBuilder;
use Builder\Tests\UpperLabelBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen008Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_008->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_008;
        // PHPStan checks that LabelBuilder is abstract: it fails when this ignore is not needed.
        $makeLabelBuilder = static fn(): object => new LabelBuilder(); // @phpstan-ignore new.abstract
        // PHP refuses it too: a subclass makes the label.
        S::expectThat($ac, S::thrown($makeLabelBuilder) instanceof \Error);
        $label = new UpperLabelBuilder()->withText('hello')->buildAsync()->await()->valueOrThrow()->resolved();
        S::expectThat($ac, $label->text === 'HELLO');
    }
}
