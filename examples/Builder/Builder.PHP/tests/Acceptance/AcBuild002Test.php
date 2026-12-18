<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\Future;
use Amp\NullCancellation;
use Builder\Requirements\Ids;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\ValidatedResult;

use function Amp\Future\await as awaitAll;

final class AcBuild002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BUILD_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_BUILD_002;
        // Fibers run the builds: the 20 builds interleave while the first one waits for its instantiation.
        $builder = new ProbeBuilder();
        $builds = awaitAll(array_map(static fn(): Future => $builder->buildAsync(null, new NullCancellation()), range(1, 20)));
        $first = $builds[0]->valueOrThrow();
        S::expectThat($ac, array_all($builds, static fn(ValidatedResult $built): bool => $built->isSuccess() && $built->valueOrThrow() === $first));
        S::expectThat($ac, $builder->instantiations() === 1 && $first->resolved() === 'made');
    }
}
