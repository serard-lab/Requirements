<?php

declare(strict_types=1);

namespace Builder;

use Result\ValidationError;

/**
 * The errors of a validation, by member.
 *
 * Each member keeps its errors in the order they came in. A member without errors still makes the validation fail.
 * Member names compare by value.
 */
final class ValidationResult
{
    /**
     * By member: the member name and its errors.
     *
     * @var array<string, array{MemberName, list<\Throwable>}>
     */
    private array $errors = [];

    public function isSuccess(): bool
    {
        return $this->errors === [];
    }

    /**
     * BUILDER:OP-ADD-ERROR
     */
    public function addError(MemberName $memberName, \Throwable $exception): void
    {
        $this->addErrors($memberName, [$exception]);
    }

    /**
     * BUILDER:OP-ADD-ERRORS
     *
     * Marks the member even when the list is empty. Null items are skipped, as C# skips them.
     *
     * @param iterable<\Throwable|null> $exceptions
     */
    public function addErrors(MemberName $memberName, iterable $exceptions): void
    {
        $key = "{$memberName->declaringType}::{$memberName->name}";
        $this->errors[$key] ??= [$memberName, []];
        foreach ($exceptions as $exception) {
            if ($exception !== null) {
                $this->errors[$key][1][] = $exception;
            }
        }
    }

    /**
     * BUILDER:OP-ADD-ERROR-PAIRS
     *
     * @param iterable<array{MemberName, \Throwable}> $errors
     */
    public function addErrorPairs(iterable $errors): void
    {
        foreach ($errors as [$memberName, $exception]) {
            $this->addError($memberName, $exception);
        }
    }

    /**
     * BUILDER:OP-TO-VALIDATION-ERROR
     *
     * One error with every message, joined with "; ", and every member, as Class.name. Without a message, the message
     * is "Validation failed.".
     */
    public function toValidationError(): ValidationError
    {
        $messages = [];
        $members = [];
        foreach ($this->errors as [$memberName, $exceptions]) {
            $members[] = (string) $memberName;
            foreach ($exceptions as $exception) {
                $messages[] = $exception->getMessage();
            }
        }
        return new ValidationError($messages === [] ? 'Validation failed.' : implode('; ', $messages), $members);
    }
}
