<?php

declare(strict_types=1);

namespace Rac\Sample\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\TestCase;
use Rac\Sample\App\Welcome;

final class WelcomeTest extends TestCase
{
    #[Test]
    public function usesThePublishedPackage(): void
    {
        self::assertSame('Hello, RaC!', Welcome::to('RaC'));
    }
}
