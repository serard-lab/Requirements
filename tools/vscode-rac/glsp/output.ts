import { createInterface } from 'node:readline';
import type { Readable } from 'node:stream';
import type { LogOutputChannel } from 'vscode';

// The launcher writes all build output to stderr because stdout carries the language protocol.
// Classify complete lines, including the zero counts in a successful MSBuild summary.
export function logToolOutput(input: Readable, output: LogOutputChannel): void {
  createInterface({ input, crlfDelay: Infinity }).on('line', line => {
    if (!line.trim()) return;
    if (/^\s*0 (error|warning)\(s\)/i.test(line) || line.startsWith('> ')) output.info(line);
    else if (/\b(error|failed|failure)\b|Exception\b/i.test(line)) output.error(line);
    else if (/\bwarning\b/i.test(line)) output.warn(line);
    else output.info(line);
  });
}
