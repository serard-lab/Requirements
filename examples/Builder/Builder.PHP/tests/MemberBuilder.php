<?php

declare(strict_types=1);

namespace Builder\Tests;

use Amp\Cancellation;
use Amp\Future;
use Builder\AbstractBuilder;
use Builder\Reference;
use Builder\Tests\Targets\InvalidOperation;
use Builder\ValidationResult;
use Builder\VisitedObjects;
use Result\ValidatedResult;

use function Amp\async;

/**
 * @extends AbstractBuilder<Member>
 */
final class MemberBuilder extends AbstractBuilder
{
    public function __construct(private readonly string $name, private readonly TeamBuilder $team)
    {
        parent::__construct();
    }

    #[\Override]
    protected function buildException(ValidatedResult $validationResult): \Throwable
    {
        return new InvalidOperation('member');
    }

    #[\Override]
    protected function instantiate(Reference $reference, VisitedObjects $visitedObjects, ?Cancellation $cancellationToken = null): Future
    {
        return async(function () use ($reference, $visitedObjects, $cancellationToken): ValidatedResult {
            $member = new Member($this->name);
            $reference->resolve($member);
            $built = $this->team->buildAsync($visitedObjects, $cancellationToken)->await();
            if ($built->isFailure()) {
                return ValidatedResult::failure($built->validationResults()[0]);
            }
            $member->team = $built->valueOrThrow()->resolved();
            return ValidatedResult::success($reference);
        });
    }

    #[\Override]
    protected function validateAsync(?Cancellation $cancellationToken = null): Future
    {
        return Future::complete(ValidatedResult::success(new ValidationResult()));
    }
}
