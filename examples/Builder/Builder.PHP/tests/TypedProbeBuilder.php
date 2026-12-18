<?php

declare(strict_types=1);

namespace Builder\Tests;

use Amp\Cancellation;
use Amp\Future;
use Builder\AbstractResultBuilder;
use Builder\MemberName;
use Builder\Reference;
use Builder\Tests\Targets\InvalidOperation;
use Builder\ValidationResult;
use Builder\VisitedObjects;
use Result\TypedResult;
use Result\ValidatedResult;

/**
 * A builder of strings that fails with InvalidOperation in typed mode.
 *
 * @extends AbstractResultBuilder<string, InvalidOperation>
 */
final class TypedProbeBuilder extends AbstractResultBuilder
{
    public int $instantiations = 0;

    /**
     * @var list<string>
     */
    private readonly array $errors;

    public function __construct(string ...$errors)
    {
        parent::__construct();
        $this->errors = array_values($errors);
    }

    /**
     * @param ValidatedResult<ValidationResult> $validation
     */
    public function untypedException(ValidatedResult $validation): \Throwable
    {
        return $this->buildException($validation);
    }

    #[\Override]
    protected function typedBuildException(ValidatedResult $validationResult): InvalidOperation
    {
        return new InvalidOperation($validationResult->valueOrThrow()->toValidationError()->errorMessage ?? '');
    }

    #[\Override]
    protected function instantiateAsync(?Cancellation $cancellationToken = null): Future
    {
        $this->instantiations++;
        return Future::complete(TypedResult::success('typed'));
    }

    #[\Override]
    protected function instantiate(Reference $reference, VisitedObjects $visitedObjects, ?Cancellation $cancellationToken = null): Future
    {
        return Future::complete(ValidatedResult::success($reference->resolve('untyped')));
    }

    #[\Override]
    protected function validateAsync(?Cancellation $cancellationToken = null): Future
    {
        $validation = new ValidationResult();
        foreach ($this->errors as $error) {
            $validation->addError(new MemberName('name', self::class), new \Exception($error));
        }
        return Future::complete(ValidatedResult::success($validation));
    }
}
