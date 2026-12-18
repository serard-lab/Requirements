<?php

declare(strict_types=1);

namespace Builder;

use Amp\Cancellation;
use Amp\Future;
use Result\TypedResult;
use Result\ValidatedResult;

use function Amp\async;

/**
 * A builder in typed mode: its build gives the object, or an error of the class that it declares. A subclass makes the
 * error from the validation, and makes the object.
 *
 * @template TClass
 * @template TException of \Throwable
 * @implements IResultBuilder<TClass, TException>
 * @extends AbstractBuilder<TClass>
 */
abstract class AbstractResultBuilder extends AbstractBuilder implements IResultBuilder
{
    /**
     * BUILDER:OP-BUILD-TYPED
     *
     * Validates, then makes the object. A failed validation gives the error that typedBuildException makes.
     *
     * @return Future<TypedResult<TClass, TException>>
     */
    public function buildResultAsync(?Cancellation $cancellationToken = null): Future
    {
        return async(function () use ($cancellationToken): TypedResult {
            $validationResult = $this->validateAsync($cancellationToken)->await();
            if (self::hasValidationErrors($validationResult)) {
                return TypedResult::failure($this->typedBuildException($validationResult));
            }
            return $this->instantiateAsync($cancellationToken)->await();
        });
    }

    /**
     * The typed error, which both modes share.
     *
     * @param ValidatedResult<ValidationResult> $validationResult
     */
    #[\Override]
    final protected function buildException(ValidatedResult $validationResult): \Throwable
    {
        return $this->typedBuildException($validationResult);
    }

    /**
     * @param ValidatedResult<ValidationResult> $validationResult
     * @return TException
     */
    abstract protected function typedBuildException(ValidatedResult $validationResult): \Throwable;

    /**
     * @return Future<TypedResult<TClass, TException>>
     */
    abstract protected function instantiateAsync(?Cancellation $cancellationToken = null): Future;

    /**
     * The reference of the typed build, which C# declares and does not implement either.
     *
     * @return Reference<TypedResult<TClass, TException>>
     * @throws \LogicException Always.
     */
    public function resultReference(): Reference
    {
        throw new \LogicException('The reference of a typed build is not implemented.');
    }
}
