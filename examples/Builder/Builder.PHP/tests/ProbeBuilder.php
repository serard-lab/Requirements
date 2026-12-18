<?php

declare(strict_types=1);

namespace Builder\Tests;

use Amp\Cancellation;
use Amp\Future;
use Builder\AbstractBuilder;
use Builder\MemberName;
use Builder\Reference;
use Builder\Tests\Targets\InvalidOperation;
use Builder\ValidationResult;
use Builder\VisitedObjects;
use Result\ValidatedResult;

use function Amp\async;
use function Amp\delay;

/**
 * A builder of strings whose hooks the criteria choose, and which records the calls to them.
 *
 * @extends AbstractBuilder<string>
 */
final class ProbeBuilder extends AbstractBuilder
{
    /**
     * @var list<string>
     */
    public array $calls = [];

    /**
     * @var (\Closure(): Future<ValidatedResult<ValidationResult>>)|null
     */
    public ?\Closure $onValidate = null;

    /**
     * @var (\Closure(Reference<string>, VisitedObjects, ?Cancellation): Future<ValidatedResult<Reference<string>>>)|null
     */
    public ?\Closure $onInstantiate = null;

    public function validations(): int
    {
        return count(array_keys($this->calls, 'validate', true));
    }

    public function instantiations(): int
    {
        return count(array_keys($this->calls, 'instantiate', true));
    }

    /**
     * A validation that holds one error per message, all about the member name of the probe.
     *
     * @return Future<ValidatedResult<ValidationResult>>
     */
    public static function invalid(string ...$messages): Future
    {
        $validation = new ValidationResult();
        foreach ($messages as $message) {
            $validation->addError(new MemberName('name', self::class), new \Exception($message));
        }
        return Future::complete(ValidatedResult::success($validation));
    }

    #[\Override]
    protected function buildException(ValidatedResult $validationResult): \Throwable
    {
        return new InvalidOperation('probe');
    }

    /**
     * Calls onInstantiate, or makes "made" after 20 milliseconds, which a cancellation stops.
     */
    #[\Override]
    protected function instantiate(Reference $reference, VisitedObjects $visitedObjects, ?Cancellation $cancellationToken = null): Future
    {
        $this->calls[] = 'instantiate';
        if ($this->onInstantiate !== null) {
            return ($this->onInstantiate)($reference, $visitedObjects, $cancellationToken);
        }
        return async(static function () use ($reference, $cancellationToken): ValidatedResult {
            delay(0.02, cancellation: $cancellationToken);
            return ValidatedResult::success($reference->resolve('made'));
        });
    }

    #[\Override]
    protected function validateAsync(?Cancellation $cancellationToken = null): Future
    {
        $this->calls[] = 'validate';
        return $this->onValidate !== null
            ? ($this->onValidate)()
            : Future::complete(ValidatedResult::success(new ValidationResult()));
    }
}
