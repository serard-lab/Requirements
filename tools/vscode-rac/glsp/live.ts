// The live graph: rac lsp reads the specifications from their sources, unsaved text included, and computes the edits
// that the diagram asks for. It runs on the host or in the rac container; the extension only maps paths.
import * as vscode from 'vscode';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { LanguageClient, LanguageClientOptions, ServerOptions, State, TransportKind } from 'vscode-languageclient/node';

export interface Rule { relation: string; marker: string; from: string[]; to: string[] }
export interface Diagnostic { id: string; message: string; file: string; line: number; column: number; length: number }
export interface Graph {
  version: number; state: 'loading' | 'building' | 'ready' | 'failed'; message?: string; framework: string;
  nodes: { id: string; kind: string; name: string }[]; edges: { from: string; relation: string; to: string }[];
  sites: { id: string; file: string; line: number; column: number; length: number; declaration: boolean }[];
  digests: Record<string, string>; diagnostics: Diagnostic[]; rules: Rule[];
}
export interface Operation { operation: string; [key: string]: unknown }
export interface EditResult { refusal?: string; edit?: unknown; inverse?: Operation; id?: string; ids?: { from: string; to: string }[] }

// The folder of the workspace inside the rac container, as WorkspaceMounts mounts it.
const mounted = '/work';

// rac in .rac/bin first, as Initialize-Rac.ps1 puts it there, then on PATH. RAC_EXECUTABLE, set by the launch
// configurations of this repository, names a build of RaC.Cli instead: an executable, or rac.dll to run with dotnet.
export function findRac(folder: vscode.WorkspaceFolder): { command: string; args: string[] } {
  const chosen = process.env.RAC_EXECUTABLE;
  if (chosen) return chosen.endsWith('.dll') ? { command: 'dotnet', args: [chosen] } : { command: chosen, args: [] };
  const local = path.join(folder.uri.fsPath, '.rac', 'bin', process.platform === 'win32' ? 'rac.exe' : 'rac');
  return { command: fs.existsSync(local) ? local : 'rac', args: [] };
}

// auto follows the platforms of the rac target in rac.toolchain.json: windows means the host, linux, the default, the container.
export function mode(folder: vscode.WorkspaceFolder): 'host' | 'container' {
  const chosen = vscode.workspace.getConfiguration('rac', folder.uri).get<string>('server', 'auto');
  if (chosen === 'host' || chosen === 'container') return chosen;
  try {
    const toolchain = JSON.parse(fs.readFileSync(path.join(folder.uri.fsPath, 'rac.toolchain.json'), 'utf8'));
    const platforms: string[] = toolchain?.targets?.rac?.platforms ?? ['linux'];
    return platforms[0] === 'windows' && process.platform === 'win32' ? 'host' : 'container';
  } catch {
    return 'container';
  }
}

export class LiveGraph implements vscode.Disposable {
  graph?: Graph;
  private client?: LanguageClient;
  private readonly changed = new vscode.EventEmitter<Graph>();
  readonly onChange = this.changed.event;
  readonly mode: 'host' | 'container';

  constructor(readonly folder: vscode.WorkspaceFolder, readonly framework: string, private readonly output: vscode.OutputChannel) {
    this.mode = mode(folder);
  }

  get ready(): boolean { return this.graph?.state === 'ready'; }

  // Starts rac lsp. Resolves once the client runs; the graph follows with rac/graphChanged.
  async start(): Promise<boolean> {
    const root = this.folder.uri.fsPath;
    const args = ['lsp', '--framework', this.framework, '--workspace', root, ...(this.mode === 'container' ? ['--target', 'rac'] : [])];
    const rac = findRac(this.folder);
    const server: ServerOptions = { command: rac.command, args: [...rac.args, ...args], transport: TransportKind.stdio, options: { cwd: root } };
    const prefix = this.folder.uri.toString().replace(/\/$/, '');
    // In the container the workspace is /work: paths are mapped both ways. The graph's own paths are relative.
    const uriConverters = this.mode === 'container' ? {
      code2Protocol: (uri: vscode.Uri) => {
        const text = uri.toString();
        return text.startsWith(prefix + '/') ? 'file://' + mounted + text.slice(prefix.length) : text;
      },
      protocol2Code: (value: string) => value.startsWith('file://' + mounted + '/')
        ? vscode.Uri.parse(prefix + value.slice(('file://' + mounted).length)) : vscode.Uri.parse(value)
    } : undefined;
    const options: LanguageClientOptions = {
      documentSelector: [{ scheme: 'file', language: 'csharp', pattern: root.replaceAll('\\', '/') + '/**/*.cs' }],
      workspaceFolder: this.folder,
      // The server does not watch the disk: a bind mount from a Windows machine does not pass file events reliably.
      synchronize: { fileEvents: [
        vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(this.folder, '{examples,src,tests}/**/*.{cs,csproj}')),
        vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(this.folder, '**/Directory.*')),
        vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(this.folder, '**/rac.inputs'))] },
      initializationOptions: { framework: this.framework, configuration: 'Release' },
      uriConverters,
      // A server that cannot start leaves the trace-only diagram: it is not restarted in a loop.
      connectionOptions: { maxRestartCount: 2 }
    };
    const client = this.client = new LanguageClient('rac', 'RaC Server', server, options);
    client.onNotification('rac/graphChanged', (graph: Graph) => {
      this.graph = graph;
      this.changed.fire(graph);
    });
    try {
      await client.start();
      return true;
    } catch (error) {
      this.output.appendLine('rac lsp did not start: ' + String(error) + '. The diagram shows the last trace, and cannot be edited.');
      this.client = undefined;
      this.graph = { version: 0, state: 'failed', message: 'rac lsp did not start: ' + String(error), framework: this.framework,
        nodes: [], edges: [], sites: [], digests: {}, diagnostics: [], rules: [] };
      this.changed.fire(this.graph);
      return false;
    }
  }

  get running(): boolean { return this.client?.state === State.Running; }

  // A request as the server receives it, without the retry of edit(): for tests.
  request<T>(method: string, parameters: unknown): Promise<T> {
    if (!this.client) return Promise.reject(new Error('The RaC server is not running.'));
    return this.client.sendRequest<T>(method, parameters);
  }

  // Sends one operation. An operation computed on an older graph is refused by the server: it is sent again once, on
  // the next graph.
  async edit(operation: Operation, versioned = true): Promise<EditResult & { workspaceEdit?: vscode.WorkspaceEdit }> {
    const client = this.client;
    if (!client || !this.graph) return { refusal: 'The RaC server is not running, so the diagram cannot change the sources.' };
    for (let attempt = 0; ; attempt++) {
      const version = this.graph.version;
      try {
        const result = await client.sendRequest<EditResult>('rac/edit', versioned ? { operation, version } : { operation });
        if (result.refusal || !result.edit) return result;
        // The editor's WorkspaceEdit carries no versions: an editor typed in since the server computed the edit is checked here.
        for (const change of (result.edit as { documentChanges?: { textDocument?: { uri: string; version: number | null } }[] }).documentChanges ?? []) {
          const expected = change.textDocument?.version;
          if (expected === undefined || expected === null) continue;
          const uri = client.protocol2CodeConverter.asUri(change.textDocument!.uri).toString();
          const open = vscode.workspace.textDocuments.find(document => document.uri.toString() === uri);
          if (open && open.version !== expected) throw Object.assign(new Error('The editor changed since the edit was computed.'), { code: -32801 });
        }
        return { ...result, workspaceEdit: await client.protocol2CodeConverter.asWorkspaceEdit(result.edit as never) };
      } catch (error) {
        if ((error as { code?: number }).code !== -32801 || attempt > 0) return { refusal: (error as Error).message };
        await new Promise<void>(resolve => {
          const once = this.onChange(() => { once.dispose(); resolve(); });
          setTimeout(() => { once.dispose(); resolve(); }, 5000);
        });
      }
    }
  }

  async dispose(): Promise<void> {
    const client = this.client;
    this.client = undefined;
    this.changed.dispose();
    if (client) await client.stop(10000).catch(() => undefined);
  }
}
