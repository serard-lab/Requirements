<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Amp\Cancellation;
use Amp\Future;
use Amp\TimeoutCancellation;
use Builder\Reference;
use Builder\Requirements\Ids;
use Builder\Tests\ProbeBuilder;
use Builder\Tests\Samples as S;
use Builder\VisitedObjects;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\ValidatedResult;

use function Amp\async;

final class AcGraph001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GRAPH_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_GRAPH_001;
        /** @var \ArrayObject<int, ValidatedResult<Reference<string>>> $nested */
        $nested = new \ArrayObject();
        $builder = new ProbeBuilder();
        $builder->onInstantiate = static fn(Reference $reference, VisitedObjects $visited, ?Cancellation $token): Future => async(
            static function () use ($builder, $nested, $reference, $visited, $token): ValidatedResult {
                $nested[] = $builder->buildAsync($visited, $token)->await();
                return ValidatedResult::success($reference->resolve('recursive'));
            },
        );
        // A build that waited for itself would never end: the check gives it 5 seconds.
        $built = $builder->buildAsync()->await(new TimeoutCancellation(5));
        // The nested build met the builder in the visited objects: it returned the reference before its resolution.
        $runs = $nested->getArrayCopy();
        S::expectThat($ac, count($runs) === 1 && $runs[0]->isSuccess() && $runs[0]->valueOrThrow() === $builder->reference());
        S::expectThat($ac, $built->valueOrThrow()->resolved() === 'recursive' && $builder->instantiations() === 1);
    }
}
