<?php

declare(strict_types=1);

namespace Builder\Tests;

use Builder\Tests\Targets\Label;
use Builder\Tests\Targets\LabelBuilder;

/**
 * Makes the label with its text in capitals.
 */
final class UpperLabelBuilder extends LabelBuilder
{
    #[\Override]
    protected function createInstance(): Label
    {
        $label = new Label();
        if ($this->text !== null) {
            $label->text = strtoupper($this->text);
        }
        return $label;
    }
}
