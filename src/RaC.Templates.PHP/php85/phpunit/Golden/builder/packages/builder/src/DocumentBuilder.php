<?php

declare(strict_types=1);

namespace Builder;

use Result\Result;

final class DocumentBuilder
{
    // The state goes here.

    public function title(): ?string
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * @return list<string>
     */
    public function sections(): array
    {
        throw new \LogicException('Not yet implemented');
    }

    /**
     * BUILDER:OP-SET-TITLE
     */
    public function setTitle(string $title): static
    {
        throw new \LogicException('Not yet implemented: BUILDER:OP-SET-TITLE');
    }

    /**
     * BUILDER:OP-ADD-SECTION
     */
    public function addSection(string $section): static
    {
        throw new \LogicException('Not yet implemented: BUILDER:OP-ADD-SECTION');
    }

    /**
     * BUILDER:OP-BUILD
     *
     * @return Result<Document, BuildError>
     */
    public function build(): Result
    {
        throw new \LogicException('Not yet implemented: BUILDER:OP-BUILD');
    }
}
