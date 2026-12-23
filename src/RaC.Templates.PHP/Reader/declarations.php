<?php

// RaC's reader of PHP declarations. rac design inspect --from php runs it with the PHP of the workspace's toolchain:
//
//     php declarations.php <output.json> <folder>...
//
// It reads every .php file under the folders with PHP's own tokenizer and writes, for each file, its namespace, its
// imports and the declarations of its classes, interfaces, traits and enums, with their members as written: names,
// modifiers, types, PHPDoc and the line and column of each name. It never includes, loads or runs a file it reads.
// A file that PHP cannot parse gets its error instead of declarations.

declare(strict_types=1);

const READER_VERSION = '1.0.0';

const BUILTIN = ['array', 'bool', 'callable', 'false', 'float', 'int', 'iterable', 'mixed', 'never', 'null', 'object',
    'parent', 'self', 'static', 'string', 'true', 'void'];

const MODIFIERS = [T_PUBLIC => 'public', T_PROTECTED => 'protected', T_PRIVATE => 'private', T_STATIC => 'static',
    T_ABSTRACT => 'abstract', T_FINAL => 'final', T_READONLY => 'readonly', T_VAR => 'public'];

/** Reads one file. */
function readDeclarations(string $path, string $shown): array
{
    $code = file_get_contents($path);
    if ($code === false) {
        return ['path' => $shown, 'error' => 'The file cannot be read.'];
    }
    try {
        $all = PhpToken::tokenize($code, TOKEN_PARSE);
    } catch (ParseError $error) {
        return ['path' => $shown, 'error' => "Line {$error->getLine()}: {$error->getMessage()}"];
    }
    // Line starts by byte offset, for the columns.
    $starts = [0];
    for ($at = strpos($code, "\n"); $at !== false; $at = strpos($code, "\n", $at + 1)) {
        $starts[] = $at + 1;
    }
    $reader = new Reader(array_values(array_filter($all, static fn(PhpToken $token) => !$token->is([T_WHITESPACE, T_COMMENT, T_OPEN_TAG, T_OPEN_TAG_WITH_ECHO, T_CLOSE_TAG, T_INLINE_HTML]))), $starts);
    return ['path' => $shown] + $reader->file();
}

final class Reader
{
    private int $at = 0;
    private string $namespace = '';
    /** @var array<string, string> */
    private array $uses = [];

    /** @param list<PhpToken> $tokens @param list<int> $starts */
    public function __construct(private readonly array $tokens, private readonly array $starts) {}

    public function file(): array
    {
        $types = [];
        $modifiers = [];
        $doc = null;
        $namespaces = [];
        while ($this->at < count($this->tokens)) {
            $token = $this->tokens[$this->at];
            if ($token->is(T_DOC_COMMENT)) {
                $doc = $token->text;
                $this->at++;
            } elseif ($token->is(T_NAMESPACE) && $this->peek(1)?->is([T_STRING, T_NAME_QUALIFIED, '{'])) {
                $this->at++;
                $this->namespace = $this->peek()?->is('{') ? '' : $this->take()->text;
                $this->uses = [];
                $namespaces[] = $this->namespace;
                $this->at++;
            } elseif ($token->is(T_USE) && !$this->peek(1)?->is('(')) {
                $this->imports();
            } elseif ($token->is(T_ATTRIBUTE)) {
                $this->skipAttribute();
            } elseif ($token->is([T_FINAL, T_ABSTRACT, T_READONLY])) {
                $modifiers[] = MODIFIERS[$token->id];
                $this->at++;
            } elseif ($token->is([T_CLASS, T_INTERFACE, T_TRAIT, T_ENUM]) && !$this->previous()?->is([T_NEW, T_DOUBLE_COLON]) && $this->peek(1)?->is(T_STRING)) {
                $types[] = $this->type($modifiers, $doc);
                $modifiers = [];
                $doc = null;
            } elseif ($token->is(T_CLASS) && $this->previous()?->is(T_NEW)) {
                // An anonymous class declares nothing that the product shows.
                while (!$this->take()->is('{')) {}
                $this->skipBlock();
            } else {
                if ($token->is([';', '{', '}'])) {
                    $modifiers = [];
                    $doc = null;
                }
                $this->at++;
            }
        }
        return ['namespaces' => $namespaces, 'types' => $types];
    }

    /** use A\B, C\D as E; use A\{B, C as D}; use function and use const declare no class. */
    private function imports(): void
    {
        $this->at++;
        $kind = $this->peek()?->is([T_FUNCTION, T_CONST]) ? $this->take()->text : 'class';
        $prefix = '';
        while (!$this->peek()->is(';')) {
            $token = $this->take();
            if ($token->is(',')) {
                continue;
            }
            if ($token->is([T_STRING, T_NAME_QUALIFIED, T_NAME_FULLY_QUALIFIED])) {
                $name = ltrim($token->text, '\\');
                if ($this->peek()->is(T_NS_SEPARATOR) && $this->peek(1)?->is('{')) {
                    $prefix = $name . '\\';
                    $this->at += 2;
                    continue;
                }
                $full = $prefix . $name;
                $alias = substr($full, strrpos('\\' . $full, '\\'));
                if ($this->peek()->is(T_AS)) {
                    $this->at++;
                    $alias = $this->take()->text;
                }
                if ($kind === 'class') {
                    $this->uses[$alias] = $full;
                }
            } elseif ($token->is('}')) {
                $prefix = '';
            }
        }
        $this->at++;
    }

    /** @param list<string> $modifiers */
    private function type(array $modifiers, ?string $doc): array
    {
        $keyword = $this->take();
        $name = $this->take();
        // PHPDoc names types as the file imports them, so the imports go with the type.
        $type = ['kind' => strtolower($keyword->text), 'name' => $name->text, 'namespace' => $this->namespace, 'uses' => (object) $this->uses, 'modifiers' => $modifiers]
            + $this->place($name) + ['doc' => $doc, 'backing' => null, 'extends' => [], 'implements' => [], 'members' => []];
        if ($type['kind'] === 'enum' && $this->peek()->is(':')) {
            $this->at++;
            $type['backing'] = $this->typeText(['{', T_IMPLEMENTS]);
        }
        while (!$this->peek()->is('{')) {
            $token = $this->take();
            if ($token->is(T_EXTENDS)) {
                $type['extends'] = $this->names();
            } elseif ($token->is(T_IMPLEMENTS)) {
                $type['implements'] = $this->names();
            }
        }
        $this->at++;
        $type['members'] = $this->members($type['kind']);
        return $type;
    }

    /** @return list<string> */
    private function names(): array
    {
        $names = [];
        while (!$this->peek()->is(['{', T_IMPLEMENTS])) {
            $token = $this->take();
            if (!$token->is(',')) {
                $names[] = $this->resolve($token->text);
            }
        }
        return $names;
    }

    /** The members of a class body, up to its closing brace. */
    private function members(string $kind): array
    {
        $members = [];
        $modifiers = [];
        $attributes = [];
        $doc = null;
        while (!$this->peek()->is('}')) {
            $token = $this->peek();
            if ($token->is(T_DOC_COMMENT)) {
                $doc = $token->text;
                $this->at++;
            } elseif ($token->is(T_ATTRIBUTE)) {
                $attributes = [...$attributes, ...$this->skipAttribute()];
            } elseif (isset(MODIFIERS[$token->id]) || $token->is([T_PUBLIC_SET, T_PROTECTED_SET, T_PRIVATE_SET])) {
                $modifiers[] = MODIFIERS[$token->id] ?? strtolower($token->text);
                $this->at++;
            } else {
                $member = match (true) {
                    $token->is(T_FUNCTION) => $this->method(),
                    $token->is(T_CASE) => $this->enumCase(),
                    $token->is(T_CONST) => $this->constant(),
                    $token->is(T_USE) => $this->traits(),
                    default => $this->property(),
                };
                $members[] = $member + ['modifiers' => $modifiers, 'attributes' => $attributes, 'doc' => $doc];
                $modifiers = [];
                $attributes = [];
                $doc = null;
            }
        }
        $this->at++;
        return $members;
    }

    private function method(): array
    {
        $this->at++;
        $byReference = false;
        if ($this->peek()->is(['&', T_AMPERSAND_NOT_FOLLOWED_BY_VAR_OR_VARARG, T_AMPERSAND_FOLLOWED_BY_VAR_OR_VARARG])) {
            $byReference = true;
            $this->at++;
        }
        $name = $this->take();
        $this->expect('(');
        $parameters = $this->parameters();
        $returns = null;
        if ($this->peek()->is(':')) {
            $this->at++;
            $returns = $this->typeText(['{', ';']);
        }
        $abstract = $this->peek()->is(';');
        $this->at++;
        if (!$abstract) {
            $this->skipBlock();
        }
        return ['kind' => 'method', 'name' => $name->text] + $this->place($name) + ['parameters' => $parameters, 'returns' => $returns, 'byReference' => $byReference, 'body' => !$abstract];
    }

    /** The parameters after (, up to the matching ). */
    private function parameters(): array
    {
        $parameters = [];
        while (!$this->peek()->is(')')) {
            $modifiers = [];
            $attributes = [];
            while (true) {
                $token = $this->peek();
                if ($token->is(T_ATTRIBUTE)) {
                    $attributes = [...$attributes, ...$this->skipAttribute()];
                } elseif (isset(MODIFIERS[$token->id]) || $token->is([T_PUBLIC_SET, T_PROTECTED_SET, T_PRIVATE_SET])) {
                    $modifiers[] = MODIFIERS[$token->id] ?? strtolower($token->text);
                    $this->at++;
                } else {
                    break;
                }
            }
            $type = $this->peek()->is([T_VARIABLE, T_ELLIPSIS, T_AMPERSAND_FOLLOWED_BY_VAR_OR_VARARG]) ? null : $this->typeText([T_VARIABLE, T_ELLIPSIS, T_AMPERSAND_FOLLOWED_BY_VAR_OR_VARARG]);
            $byReference = false;
            $variadic = false;
            while (!$this->peek()->is(T_VARIABLE)) {
                $flag = $this->take();
                $byReference = $byReference || $flag->is(T_AMPERSAND_FOLLOWED_BY_VAR_OR_VARARG);
                $variadic = $variadic || $flag->is(T_ELLIPSIS);
            }
            $variable = $this->take();
            $default = false;
            if ($this->peek()->is('=')) {
                $default = true;
                $this->skipExpression([',', ')']);
            }
            if ($this->peek()->is('{')) {
                // A promoted property with hooks.
                $this->at++;
                $this->skipBlock();
            }
            $parameters[] = ['name' => substr($variable->text, 1)] + $this->place($variable)
                + ['type' => $type, 'modifiers' => $modifiers, 'attributes' => $attributes, 'default' => $default, 'byReference' => $byReference, 'variadic' => $variadic];
            if ($this->peek()->is(',')) {
                $this->at++;
            }
        }
        $this->at++;
        return $parameters;
    }

    private function enumCase(): array
    {
        $this->at++;
        $name = $this->take();
        $value = null;
        if ($this->peek()->is('=')) {
            $this->at++;
            $start = $this->at;
            $this->skipExpression([';']);
            $value = implode(' ', array_map(static fn(PhpToken $token) => $token->text, array_slice($this->tokens, $start, $this->at - $start)));
        }
        $this->expect(';');
        return ['kind' => 'case', 'name' => $name->text] + $this->place($name) + ['value' => $value];
    }

    private function constant(): array
    {
        $this->at++;
        $start = $this->at;
        // A typed constant names its type first: const string NAME = ...
        while (!$this->peek(1)?->is('=')) {
            $this->at++;
        }
        $type = $this->at > $start ? $this->text($start, $this->at) : null;
        $name = $this->take();
        $this->skipExpression([';']);
        $this->at++;
        return ['kind' => 'constant', 'name' => $name->text] + $this->place($name) + ['type' => $type];
    }

    private function traits(): array
    {
        $first = $this->tokens[$this->at + 1];
        $this->at++;
        $names = [];
        while (!$this->peek()->is([';', '{'])) {
            $token = $this->take();
            if (!$token->is(',')) {
                $names[] = $this->resolve($token->text);
            }
        }
        if ($this->take()->is('{')) {
            $this->skipBlock();
        }
        return ['kind' => 'trait', 'name' => implode(', ', $names)] + $this->place($first);
    }

    /** One or more properties of one declaration: [type] $a [= x], $b; or $a { hooks }. */
    private function property(): array
    {
        $type = $this->peek()->is(T_VARIABLE) ? null : $this->typeText([T_VARIABLE]);
        $variable = $this->take();
        $names = [substr($variable->text, 1)];
        $hooks = false;
        while (!$this->peek()->is([';', '{'])) {
            $token = $this->take();
            if ($token->is(T_VARIABLE)) {
                $names[] = substr($token->text, 1);
            } elseif ($token->is('=')) {
                $this->skipExpression([',', ';', '{']);
            }
        }
        if ($this->take()->is('{')) {
            $hooks = true;
            $this->skipBlock();
        }
        return ['kind' => 'property', 'name' => implode(', ', $names)] + $this->place($variable) + ['type' => $type, 'hooks' => $hooks];
    }

    /** A type as written up to one of the stops, with class names resolved to their full names, after a backslash. */
    private function typeText(array $stops): string
    {
        $parts = [];
        while (!$this->peek()->is($stops)) {
            $token = $this->take();
            $parts[] = $token->is([T_STRING, T_NAME_QUALIFIED, T_NAME_FULLY_QUALIFIED, T_NAME_RELATIVE, T_ARRAY, T_CALLABLE, T_STATIC])
                ? $this->resolve($token->text) : $token->text;
        }
        return implode('', $parts);
    }

    /** A class name as the file means it: \Full\Name. A built-in type stays as it is, in lower case. */
    public function resolve(string $name): string
    {
        if (in_array(strtolower($name), BUILTIN, true)) {
            return strtolower($name);
        }
        if (str_starts_with($name, '\\')) {
            return $name;
        }
        if (str_starts_with(strtolower($name), 'namespace\\')) {
            return '\\' . ltrim($this->namespace . '\\' . substr($name, 10), '\\');
        }
        $first = explode('\\', $name)[0];
        if (isset($this->uses[$first])) {
            return '\\' . $this->uses[$first] . substr($name, strlen($first));
        }
        return '\\' . ltrim($this->namespace . '\\' . $name, '\\');
    }

    /** Skips #[...], and returns the names of the attributes in it. */
    private function skipAttribute(): array
    {
        $this->at++;
        $names = [];
        $depth = 1;
        $expectName = true;
        while ($depth > 0) {
            $token = $this->take();
            if ($token->is(['[', '(', '{', T_ATTRIBUTE])) {
                $depth++;
            } elseif ($token->is([']', ')', '}'])) {
                $depth--;
            }
            if ($depth === 1 && $expectName && $token->is([T_STRING, T_NAME_QUALIFIED, T_NAME_FULLY_QUALIFIED])) {
                $names[] = ltrim($this->resolve($token->text), '\\');
                $expectName = false;
            } elseif ($depth === 1 && $token->is(',')) {
                $expectName = true;
            }
        }
        return $names;
    }

    /** Skips what follows an opening brace that was taken, up to its closing brace. */
    private function skipBlock(): void
    {
        for ($depth = 1; $depth > 0;) {
            $token = $this->take();
            if ($token->is(['{', T_CURLY_OPEN, T_DOLLAR_OPEN_CURLY_BRACES])) {
                $depth++;
            } elseif ($token->is('}')) {
                $depth--;
            }
        }
    }

    /** Skips an expression up to one of the stops at its own depth, which stays to be read. */
    private function skipExpression(array $stops): void
    {
        $depth = 0;
        while ($depth > 0 || !$this->peek()->is($stops)) {
            $token = $this->take();
            if ($token->is(['(', '[', '{', T_CURLY_OPEN, T_DOLLAR_OPEN_CURLY_BRACES, T_ATTRIBUTE])) {
                $depth++;
            } elseif ($token->is([')', ']', '}'])) {
                $depth--;
            }
        }
    }

    private function text(int $from, int $to): string
    {
        return implode('', array_map(fn(PhpToken $token) => $token->is([T_STRING, T_NAME_QUALIFIED, T_NAME_FULLY_QUALIFIED, T_NAME_RELATIVE, T_ARRAY, T_CALLABLE, T_STATIC])
            ? $this->resolve($token->text) : $token->text, array_slice($this->tokens, $from, $to - $from)));
    }

    private function expect(string $text): void
    {
        $token = $this->take();
        if ($token->text !== $text) {
            throw new UnexpectedValueException("Line {$token->line}: '{$text}' was expected, not '{$token->text}'.");
        }
    }

    private function take(): PhpToken
    {
        return $this->tokens[$this->at++] ?? throw new UnexpectedValueException('The file ends inside a declaration.');
    }

    private function peek(int $ahead = 0): ?PhpToken
    {
        return $this->tokens[$this->at + $ahead] ?? null;
    }

    private function previous(): ?PhpToken
    {
        for ($back = $this->at - 1; $back >= 0; $back--) {
            if (!$this->tokens[$back]->is(T_DOC_COMMENT)) {
                return $this->tokens[$back];
            }
        }
        return null;
    }

    /** The line and the column of a token, both from 1. The column counts bytes. */
    private function place(PhpToken $token): array
    {
        return ['line' => $token->line, 'column' => $token->pos - $this->starts[$token->line - 1] + 1];
    }
}

if ($argc < 3) {
    fwrite(STDERR, "Usage: php declarations.php <output.json> <folder>...\n");
    exit(2);
}
$files = [];
foreach (array_slice($argv, 2) as $folder) {
    if (!is_dir($folder)) {
        continue;
    }
    $iterator = new RecursiveIteratorIterator(new RecursiveDirectoryIterator($folder, FilesystemIterator::SKIP_DOTS));
    foreach ($iterator as $file) {
        if ($file->isFile() && strtolower($file->getExtension()) === 'php') {
            $files[] = str_replace('\\', '/', $file->getPathname());
        }
    }
}
sort($files, SORT_STRING);
$read = [];
foreach ($files as $file) {
    try {
        $read[] = readDeclarations($file, $file);
    } catch (Throwable $error) {
        // A file that PHP parses and this reader does not follow is reported, never skipped.
        $read[] = ['path' => $file, 'error' => 'RaC cannot read it: ' . $error->getMessage()];
    }
}
$json = json_encode(['reader' => READER_VERSION, 'files' => $read], JSON_PRETTY_PRINT | JSON_UNESCAPED_SLASHES | JSON_UNESCAPED_UNICODE | JSON_THROW_ON_ERROR);
if (file_put_contents($argv[1], $json . "\n") === false) {
    fwrite(STDERR, "Cannot write {$argv[1]}.\n");
    exit(1);
}
