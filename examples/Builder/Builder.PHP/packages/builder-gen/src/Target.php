<?php

declare(strict_types=1);

namespace BuilderGen;

/**
 * A class that BuilderAttribute marks: what its builder needs to know.
 */
final readonly class Target
{
    /**
     * @param list<Field> $fields
     * @param string $instantiation init, ctor, custom or factory:<method>.
     * @param string|null $exception The class of the typed builder's error, as the generated code names it.
     */
    public function __construct(
        public string $namespace,
        public string $name,
        public string $source,
        public array $fields,
        public string $instantiation,
        public ?string $exception,
    ) {}

    /**
     * The class name with its namespace.
     */
    public function qualifiedName(): string
    {
        return $this->namespace === '' ? $this->name : "{$this->namespace}\\{$this->name}";
    }

    /**
     * Whether the builder is abstract: a typed builder leaves instantiateAsync to a subclass, and a custom one leaves
     * createInstance.
     */
    public function isAbstract(): bool
    {
        return $this->exception !== null || $this->instantiation === 'custom';
    }
}
