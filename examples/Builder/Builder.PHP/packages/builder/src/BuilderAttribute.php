<?php

declare(strict_types=1);

namespace Builder;

/**
 * Marks a class whose builder builder-gen writes.
 *
 * instantiation says how the builder makes the object: "init" by default, new X() then its properties; "ctor", its
 * constructor with the properties in their order; "factory:<method>", a static method of the class with them; or
 * "custom", which leaves createInstance to a subclass. exception, the class of an error, makes a typed builder.
 */
#[\Attribute(\Attribute::TARGET_CLASS)]
final class BuilderAttribute
{
    /**
     * @param class-string<\Throwable>|null $exception
     */
    public function __construct(private ?string $exception = null, private string $instantiation = 'init') {}

    /**
     * @return class-string<\Throwable>|null
     */
    public function exception(): ?string
    {
        return $this->exception;
    }

    /**
     * @param class-string<\Throwable>|null $exception
     */
    public function setException(?string $exception): void
    {
        $this->exception = $exception;
    }

    public function instantiation(): string
    {
        return $this->instantiation;
    }

    public function setInstantiation(string $instantiation): void
    {
        $this->instantiation = $instantiation;
    }
}
