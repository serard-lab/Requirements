// This computer's box positions, kept like a .env in .rac-layout.local.yaml at the root of the workspace folder.
// Git ignores the file. It is read again when it changes, so a position typed by hand shows at once.
import * as vscode from 'vscode';
import * as fs from 'node:fs';

// eslint-disable-next-line @typescript-eslint/no-require-imports
const { viewKey, parseLayout, writeLayout, renameIds } = require('../layout');

export type Point = { x: number; y: number };
export type Positions = Record<string, Point>;

export const layoutFile = '.rac-layout.local.yaml';

export class LayoutFile implements vscode.Disposable {
  private views: Record<string, Positions> = {};
  // A file that does not match the schema is reported once and never overwritten until it is fixed.
  private broken?: string;
  private timer?: NodeJS.Timeout;
  private written?: string;
  private readonly watcher: vscode.FileSystemWatcher;
  private readonly changed = new vscode.EventEmitter<void>();
  readonly onChange = this.changed.event;
  readonly uri: vscode.Uri;

  constructor(readonly folder: vscode.WorkspaceFolder) {
    this.uri = vscode.Uri.joinPath(folder.uri, layoutFile);
    this.watcher = vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(folder, layoutFile));
    const reload = () => this.load().then(() => this.changed.fire());
    this.watcher.onDidChange(reload);
    this.watcher.onDidCreate(reload);
    this.watcher.onDidDelete(reload);
  }

  async load(): Promise<void> {
    let text: string;
    try {
      text = Buffer.from(await vscode.workspace.fs.readFile(this.uri)).toString('utf8');
    } catch {
      this.views = {};
      this.broken = undefined;
      return;
    }
    if (text === this.written) return;
    const parsed: { views?: Record<string, Positions>; error?: string } = parseLayout(text);
    if (parsed.error || !parsed.views) {
      if (this.broken !== parsed.error)
        vscode.window.showWarningMessage(layoutFile + ', ' + parsed.error + ' The box positions are not saved until it is fixed.');
      this.broken = parsed.error;
      return;
    }
    this.broken = undefined;
    this.views = parsed.views;
  }

  get(focus: string): Positions {
    return this.views[viewKey(focus)] ?? {};
  }

  // Positions of the boxes on screen. An ID that is no longer drawn is kept: it may come back on another branch.
  set(focus: string, positions: Positions): void {
    const key = viewKey(focus), before = this.views[key] ?? {};
    const after = { ...before, ...positions };
    if (JSON.stringify(after) === JSON.stringify(before)) return;
    this.views[key] = after;
    this.save();
  }

  forget(focus: string): void {
    if (!(viewKey(focus) in this.views)) return;
    delete this.views[viewKey(focus)];
    this.save();
  }

  // A rename that changes stable IDs moves their positions, and the views named after them.
  rename(changes: { from: string; to: string }[]): void {
    if (!changes.length) return;
    this.views = renameIds(this.views, changes);
    this.save();
  }

  private save(): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.write(), 1000);
  }

  private write(): void {
    this.timer = undefined;
    if (this.broken) return;
    const text: string = writeLayout(this.views);
    this.written = text;
    try { fs.writeFileSync(this.uri.fsPath, text, 'utf8'); } catch { /* A read-only folder keeps the positions in memory. */ }
  }

  dispose(): void {
    // Positions moved in the last second are not lost.
    if (this.timer) {
      clearTimeout(this.timer);
      this.write();
    }
    this.watcher.dispose();
    this.changed.dispose();
  }
}
