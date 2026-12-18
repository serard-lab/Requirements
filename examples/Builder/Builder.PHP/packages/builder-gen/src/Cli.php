<?php

declare(strict_types=1);

namespace BuilderGen;

/**
 * The builder-gen command: builder-gen <file or folder>...
 */
final class Cli
{
    /**
     * Writes the builders of the targets that the arguments name, and returns the exit code: 0, 1 when a builder cannot
     * be written, 2 without an argument.
     *
     * @param list<string> $arguments
     */
    public static function main(array $arguments): int
    {
        if ($arguments === []) {
            fwrite(STDERR, "usage: builder-gen <file or folder>...\n");
            return 2;
        }
        try {
            $written = Generator::generate($arguments);
        } catch (\RuntimeException|\InvalidArgumentException $error) {
            fwrite(STDERR, "builder-gen: {$error->getMessage()}\n");
            return 1;
        }
        foreach ($written as $path) {
            fwrite(STDOUT, "builder-gen wrote {$path}\n");
        }
        return 0;
    }
}
