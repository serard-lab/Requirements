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

/**
 * @extends AbstractBuilder<Item>
 */
final class ItemBuilder extends AbstractBuilder
{
    public int $instantiations = 0;

    private ?string $name = null;

    private bool $invalid = false;

    public function withName(string $value): static
    {
        $this->name = $value;
        return $this;
    }

    public function invalid(): static
    {
        $this->invalid = true;
        return $this;
    }

    #[\Override]
    protected function buildException(ValidatedResult $validationResult): \Throwable
    {
        return new InvalidOperation('item');
    }

    #[\Override]
    protected function instantiate(Reference $reference, VisitedObjects $visitedObjects, ?Cancellation $cancellationToken = null): Future
    {
        $this->instantiations++;
        return Future::complete(ValidatedResult::success($reference->resolve(new Item($this->name ?? 'default'))));
    }

    #[\Override]
    protected function validateAsync(?Cancellation $cancellationToken = null): Future
    {
        $validation = new ValidationResult();
        if ($this->invalid) {
            $validation->addError(new MemberName('name', self::class), new \Exception('invalid item'));
        }
        return Future::complete(ValidatedResult::success($validation));
    }
}
