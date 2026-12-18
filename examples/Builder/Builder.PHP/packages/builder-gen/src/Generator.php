<?php

declare(strict_types=1);

namespace BuilderGen;

/**
 * Writes the builders of the classes that BuilderAttribute marks.
 *
 * For each target, such as Product in Product.php, it writes ProductBuilder.php next to it, in its namespace, so that
 * PSR-4 finds it. It writes a file only when its text changes, so that a committed builder can be checked where the
 * sources are read-only. In a folder, it deletes the builders that it wrote for targets that are gone.
 */
final class Generator
{
    /**
     * Writes the builders of every target that the paths hold, and returns the files that changed.
     *
     * The builders of one file may build the targets of another, so every file is read first.
     *
     * @param list<string> $paths Files, or folders whose PHP files it reads, without the builders that it wrote.
     * @return list<string>
     * @throws \InvalidArgumentException When a target cannot have a builder, with the reason.
     * @throws \RuntimeException When a builder is out of date and cannot be written, with the command that writes it.
     */
    public static function generate(array $paths): array
    {
        $sources = [];
        $folders = [];
        foreach ($paths as $path) {
            if (is_dir($path)) {
                $folders[] = $path;
                $files = glob(rtrim($path, '/\\') . '/*.php') ?: [];
                sort($files);
                $sources = [...$sources, ...array_filter($files, static fn(string $file): bool => !self::generated($file))];
            } elseif (is_file($path)) {
                $sources[] = $path;
            } else {
                throw new \InvalidArgumentException("{$path} is neither a file nor a folder.");
            }
        }
        $targets = [];
        foreach ($sources as $source) {
            $targets = [...$targets, ...Reader::read($source, self::contents($source))];
        }
        $known = [];
        foreach ($targets as $target) {
            $known[$target->qualifiedName()] = $target;
        }
        $written = [];
        $outputs = [];
        foreach ($targets as $target) {
            $output = dirname($target->source) . "/{$target->name}Builder.php";
            if (is_file($output) && !self::generated($output)) {
                throw new \InvalidArgumentException("{$output} exists and builder-gen did not write it: rename the class or the file.");
            }
            $text = Writer::write($target, $known);
            if (!is_file($output) || self::contents($output) !== $text) {
                self::change($output, static fn(): bool => @file_put_contents($output, $text) !== false, $paths);
                $written[] = $output;
            }
            $outputs[] = realpath($output) ?: $output;
        }
        foreach ($folders as $folder) {
            foreach (glob(rtrim($folder, '/\\') . '/*Builder.php') ?: [] as $file) {
                if (self::generated($file) && !in_array(realpath($file) ?: $file, $outputs, true)) {
                    self::change($file, static fn(): bool => @unlink($file), $paths);
                    $written[] = $file;
                }
            }
        }
        return $written;
    }

    /**
     * Whether builder-gen wrote a file: its third line says so.
     */
    private static function generated(string $file): bool
    {
        $lines = file($file, FILE_IGNORE_NEW_LINES) ?: [];
        return str_starts_with($lines[2] ?? '', Writer::MARKER);
    }

    private static function contents(string $file): string
    {
        $contents = file_get_contents($file);
        if ($contents === false) {
            throw new \RuntimeException("{$file} cannot be read.");
        }
        return $contents;
    }

    /**
     * Writes or deletes a file, or says how to do it where the sources are read-only.
     *
     * @param \Closure(): bool $change
     * @param list<string> $paths
     */
    private static function change(string $file, \Closure $change, array $paths): void
    {
        if ($change()) {
            return;
        }
        $reason = error_get_last()['message'] ?? 'unknown error';
        $folder = dirname($file);
        $arguments = implode(' ', $paths);
        throw new \RuntimeException(
            "{$file} is out of date and cannot be written here ({$reason}). Run builder-gen where it can write, such as"
            . " with rac run --write {$folder} -- vendor/bin/builder-gen {$arguments}.",
        );
    }
}
