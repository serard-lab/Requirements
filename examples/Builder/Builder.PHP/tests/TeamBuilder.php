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
 * Builds a team, then its members, which build the team again: the visited objects end the cycle.
 *
 * @extends AbstractBuilder<Team>
 */
final class TeamBuilder extends AbstractBuilder
{
    /**
     * @var list<string>
     */
    private readonly array $members;

    public function __construct(private readonly string $name, string ...$members)
    {
        parent::__construct();
        $this->members = array_values($members);
    }

    #[\Override]
    protected function buildException(ValidatedResult $validationResult): \Throwable
    {
        return new InvalidOperation('team');
    }

    #[\Override]
    protected function instantiate(Reference $reference, VisitedObjects $visitedObjects, ?Cancellation $cancellationToken = null): Future
    {
        return async(function () use ($reference, $visitedObjects, $cancellationToken): ValidatedResult {
            $team = new Team($this->name);
            $reference->resolve($team);
            foreach ($this->members as $name) {
                $built = new MemberBuilder($name, $this)->buildAsync($visitedObjects, $cancellationToken)->await();
                if ($built->isFailure()) {
                    return ValidatedResult::failure($built->validationResults()[0]);
                }
                $team->members[] = $built->valueOrThrow()->resolved();
            }
            return ValidatedResult::success($reference);
        });
    }

    #[\Override]
    protected function validateAsync(?Cancellation $cancellationToken = null): Future
    {
        return Future::complete(ValidatedResult::success(new ValidationResult()));
    }
}
