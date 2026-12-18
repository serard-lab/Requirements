<?php

declare(strict_types=1);

return (new PhpCsFixer\Config())
    ->setUnsupportedPhpVersionAllowed(true)
    ->setRules(['@PER-CS' => true])
    ->setFinder(PhpCsFixer\Finder::create()->in([__DIR__ . '/packages', __DIR__ . '/tests']));
