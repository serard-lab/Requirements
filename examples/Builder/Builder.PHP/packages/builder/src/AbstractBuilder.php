<?php

declare(strict_types=1);

namespace Builder;

use Amp\Cancellation;
use Amp\DeferredFuture;
use Amp\Future;
use Result\ValidatedResult;
use Result\ValidationError;

use function Amp\async;

/**
 * A builder that validates, then makes its object once, and resolves its reference with it.
 *
 * Concurrent builds wait for the first one and share its reference. A subclass says how to validate and how to make the
 * object. A subclass with a constructor calls this one.
 *
 * A build is an amphp fiber. C#'s CancellationToken is an Amp\Cancellation: a build whose cancellation is requested
 * before its turn throws Amp\CancelledException, as C# throws an OperationCanceledException.
 *
 * @template TClass
 * @implements IReferenceBuilder<TClass>
 */
abstract class AbstractBuilder implements IReferenceBuilder
{
    /**
     * @var Reference<TClass>
     */
    private Reference $reference;

    /**
     * The end of the last build: the next build waits for it.
     *
     * @var Future<null>|null
     */
    private ?Future $lastBuild = null;

    public function __construct()
    {
        /** @var Reference<TClass> $reference */
        $reference = new Reference();
        $this->reference = $reference;
    }

    /**
     * BUILDER:OP-REFERENCE
     *
     * @return Reference<TClass>
     */
    public function reference(): Reference
    {
        return $this->reference;
    }

    /**
     * BUILDER:OP-BUILD
     *
     * A builder that the visited objects already hold, or whose reference is resolved, returns its reference at once.
     * Otherwise the build waits for the builds before it, validates, then instantiates.
     *
     * @return Future<ValidatedResult<Reference<TClass>>>
     */
    public function buildAsync(?VisitedObjects $visitedObjects = null, ?Cancellation $cancellationToken = null): Future
    {
        return async(function () use ($visitedObjects, $cancellationToken): ValidatedResult {
            $visited = $visitedObjects ?? new VisitedObjects();
            if ($visited->isVisited($this, $this) || $this->reference->isResolved()) {
                return ValidatedResult::success($this->reference);
            }
            $turn = $this->lock($cancellationToken);
            try {
                // @phpstan-ignore if.alwaysFalse (the build before this one may have resolved it while this one waited)
                if ($this->reference->isResolved()) {
                    return ValidatedResult::success($this->reference);
                }
                $validationResult = $this->validateAsync($cancellationToken)->await();
                if (self::hasValidationErrors($validationResult)) {
                    return ValidatedResult::failure(self::toFailureValidationResult($validationResult));
                }
                return $this->instantiateAndResolve($visited, $cancellationToken);
            } finally {
                $turn->complete();
            }
        });
    }

    /**
     * Whether a validation failed, or holds errors.
     *
     * @param ValidatedResult<ValidationResult> $validationResult
     */
    protected static function hasValidationErrors(ValidatedResult $validationResult): bool
    {
        return $validationResult->isFailure() || !$validationResult->valueOrThrow()->isSuccess();
    }

    /**
     * The error of a failed validation, or the errors that it holds, as one.
     *
     * @param ValidatedResult<ValidationResult> $validationResult
     */
    protected static function toFailureValidationResult(ValidatedResult $validationResult): ValidationError
    {
        if ($validationResult->isFailure()) {
            return $validationResult->validationResult() ?? new ValidationError('Validation failed.');
        }
        return $validationResult->valueOrThrow()->toValidationError();
    }

    /**
     * @param ValidatedResult<ValidationResult> $validationResult
     */
    abstract protected function buildException(ValidatedResult $validationResult): \Throwable;

    /**
     * Makes the object. It returns the reference that it was given, resolved, or another resolved reference, whose
     * object the builder's reference takes.
     *
     * @param Reference<TClass> $reference
     * @return Future<ValidatedResult<Reference<TClass>>>
     */
    abstract protected function instantiate(Reference $reference, VisitedObjects $visitedObjects, ?Cancellation $cancellationToken = null): Future;

    /**
     * @return Future<ValidatedResult<ValidationResult>>
     */
    abstract protected function validateAsync(?Cancellation $cancellationToken = null): Future;

    /**
     * @return ValidatedResult<Reference<TClass>>
     */
    private function instantiateAndResolve(VisitedObjects $visitedObjects, ?Cancellation $cancellationToken): ValidatedResult
    {
        $instantiated = $this->instantiate($this->reference, $visitedObjects, $cancellationToken)->await();
        if ($instantiated->isFailure()) {
            return $instantiated;
        }
        $built = $instantiated->valueOrThrow();
        if ($built === $this->reference) {
            return $instantiated;
        }
        if (!$built->isResolved()) {
            return ValidatedResult::failure(
                new ValidationError('Instantiate must return the provided reference or a resolved reference.'),
            );
        }
        return ValidatedResult::success($this->reference->resolve($built->resolved()));
    }

    /**
     * Waits for the builds before this one, and returns the turn of this build, which it completes when it ends.
     *
     * @return DeferredFuture<null>
     * @throws \Amp\CancelledException When the cancellation is requested before the turn of this build.
     */
    private function lock(?Cancellation $cancellationToken): DeferredFuture
    {
        $cancellationToken?->throwIfRequested();
        $previous = $this->lastBuild;
        /** @var DeferredFuture<null> $turn */
        $turn = new DeferredFuture();
        $this->lastBuild = $turn->getFuture();
        if ($previous === null) {
            return $turn;
        }
        try {
            $previous->await($cancellationToken);
        } catch (\Throwable $cancelled) {
            // The builds after this one still wait for those before it.
            $previous->finally(static fn() => $turn->complete())->ignore();
            throw $cancelled;
        }
        return $turn;
    }
}
