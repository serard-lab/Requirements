// The live graph: rac lsp reads the specifications from their sources, unsaved text included, and computes the edits
// that the diagram asks for. It runs on the host or in the rac container; the extension only maps paths.
import * as vscode from 'vscode';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { logToolOutput } from './output';
import { LanguageClient, LanguageClientOptions, ServerOptions, State } from 'vscode-languageclient/node';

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

// rac/building: the projects that the server builds again after a change on disk, then none once the build ends, with
// whether the build changed the manifests, so that the workspace was loaded again.
export interface Building { projects: string[]; failed: string[]; changed?: string[]; seconds?: number; reloaded?: boolean }

// The server builds again the projects of a change on disk. On the host, the checks after a save already build the
// same folders, and two builds at once would collide: there the server rebuilds only when the checks are manual.
export function rebuildsOnChange(folder: vscode.WorkspaceFolder, serverMode: 'host' | 'container'): boolean {
  return serverMode === 'container' || vscode.workspace.getConfiguration('rac', folder.uri).get<string>('checks', 'afterSave') === 'manual';
}

export class LiveGraph implements vscode.Disposable {
  graph?: Graph;
  // The projects being built again, while the graph stays live.
  building: string[] = [];
  private client?: LanguageClient;
  private readonly changed = new vscode.EventEmitter<Graph>();
  readonly onChange = this.changed.event;
  private readonly built = new vscode.EventEmitter<Building>();
  readonly onBuilding = this.built.event;
  readonly mode: 'host' | 'container';

  constructor(readonly folder: vscode.WorkspaceFolder, readonly framework: string, private readonly output: vscode.LogOutputChannel) {
    this.mode = mode(folder);
  }

  get ready(): boolean { return this.graph?.state === 'ready'; }

  private failed(message: string): void {
    this.output.error(message);
    this.graph = { version: 0, state: 'failed', message, framework: this.framework,
      nodes: [], edges: [], sites: [], digests: {}, diagnostics: [], rules: [] };
    this.changed.fire(this.graph);
  }

  // Starts rac lsp. Resolves once the client runs; the graph follows with rac/graphChanged.
  async start(): Promise<boolean> {
    const root = this.folder.uri.fsPath;
    // In the container, the build is kept in a named volume for the next start, unless rac.containerBuild discards it.
    const discard = vscode.workspace.getConfiguration('rac', this.folder.uri).get<string>('containerBuild', 'keep') === 'discard';
    const rebuild = rebuildsOnChange(this.folder, this.mode);
    const args = ['lsp', '--framework', this.framework, '--workspace', root,
      ...(this.mode === 'container' ? ['--target', 'rac', ...(discard ? ['--discard-build'] : [])] : []),
      ...(rebuild ? ['--rebuild-on-change'] : [])];
    const rac = findRac(this.folder);
    const started = Date.now();
    const configured = vscode.workspace.getConfiguration('rac', this.folder.uri).get('server', 'auto');
    this.output.info('Starting RaC server (' + this.mode + ', ' + this.framework + ', rac.server=' + configured + ').');
    this.output.info('> ' + [rac.command, ...rac.args, ...args].map(arg => /\s/.test(arg) ? '"' + arg + '"' : arg).join(' '));
    if (this.mode === 'container') this.output.info((discard
      ? 'Container startup builds rac and the specification projects from the start. This can take several minutes.'
      : 'Container startup builds what changed in rac and the specification projects since the last start, and skips the build when nothing did. The first start builds everything and can take several minutes.') +
      ' It builds only ' + this.framework + '. The .rac-scaffold.json files of the workspaces name the specification projects.');
    this.output.info(rebuild
      ? 'A saved source, project file or Directory.* file builds its projects again for ' + this.framework + '.'
      : 'The server does not build on change: the checks after a save build the projects (rac.checks is afterSave).');
    // Executables use stdio by default. Explicit TransportKind.stdio adds an unsupported --stdio argument.
    // Podman can take more than the client's two-second kill timeout to remove the container after LSP exit.
    // The launcher needs to finish its cleanup after the protocol connection closes.
    const processOptions = { cwd: root, detached: this.mode === 'container', windowsHide: true };
    const server: ServerOptions = { command: rac.command, args: [...rac.args, ...args], options: processOptions };
    const prefix = this.folder.uri.toString().replace(/\/$/, '');
    // In the container the workspace is /work: paths are mapped both ways. The graph's own paths are relative.
    const uriConverters = this.mode === 'container' ? {
      code2Protocol: (uri: vscode.Uri) => {
        const text = uri.toString();
        return text === prefix || text.startsWith(prefix + '/') ? 'file://' + mounted + text.slice(prefix.length) : text;
      },
      protocol2Code: (value: string) => value === 'file://' + mounted || value.startsWith('file://' + mounted + '/')
        ? vscode.Uri.parse(prefix + value.slice(('file://' + mounted).length)) : vscode.Uri.parse(value)
    } : {
      // VS Code escapes a drive colon as %3A. System.Uri.LocalPath treats that as a Unix path on Windows.
      code2Protocol: (uri: vscode.Uri) => uri.toString().replace(/^file:\/\/\/([a-z])%3A/i, 'file:///$1:'),
      protocol2Code: (value: string) => vscode.Uri.parse(value)
    };
    const options: LanguageClientOptions = {
      outputChannel: this.output,
      stdioOptions: { stdout: logToolOutput, stderr: logToolOutput },
      documentSelector: [{ scheme: 'file', language: 'csharp', pattern: { baseUri: prefix, pattern: '**/*.cs' } }],
      workspaceFolder: this.folder,
      // The editor watches the disk for the server, which builds again what changed: a bind mount from a Windows machine
      // does not pass the host's file events to the container.
      synchronize: { fileEvents: [
        vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(this.folder, '{examples,src,tests}/**/*.{cs,csproj}')),
        vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(this.folder, '**/Directory.*')),
        vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(this.folder, '**/rac.inputs'))] },
      initializationOptions: { framework: this.framework, configuration: 'Release' },
      // The server already waits for a pause in typing. Forward full text immediately to avoid a second 250 ms delay.
      middleware: {
        didChange: async event => {
          const params = client.code2ProtocolConverter.asChangeTextDocumentParams(event.document);
          await client.sendNotification('textDocument/didChange', params);
        }
      },
      uriConverters,
      // A server that cannot start leaves the trace-only diagram: it is not restarted in a loop.
      connectionOptions: { maxRestartCount: 2 }
    };
    const client = this.client = new LanguageClient('rac', 'RaC Server', server, options);
    client.onDidChangeState(({ newState }) => {
      if (this.client !== client) return;
      if (newState === State.Running) this.output.info('RaC server connected. Reading workspace sources.');
      if (newState === State.Stopped && this.graph && this.graph.state !== 'failed')
        this.failed('The RaC server stopped. Diagram editing is unavailable.');
    });
    client.onNotification('rac/graphChanged', (graph: Graph) => {
      if (this.client !== client) return;
      if (graph.state === 'failed') this.output.error(graph.message ?? 'RaC could not read the sources.');
      else if (graph.state === 'ready') {
        const summary = graph.nodes.length + ' nodes, ' + graph.edges.length + ' relations, ' + graph.diagnostics.length + ' diagnostics.';
        if (!this.ready) this.output.info('RaC server ready. Editing enabled. ' + summary +
          ' Elapsed: ' + ((Date.now() - started) / 1000).toFixed(1) + ' s.');
        else this.output.debug('Updated graph v' + graph.version + '. ' + summary);
      } else if (this.graph?.state !== graph.state) {
        this.output.info(graph.state === 'building' ? 'Building ' + graph.framework + '…' : 'Reading workspace sources…');
      }
      this.graph = graph;
      this.changed.fire(graph);
    });
    // The server writes what it builds, why, and how long it took to its log, which is this channel. The status bar
    // shows the build meanwhile.
    client.onNotification('rac/building', (building: Building) => {
      if (this.client !== client) return;
      this.output.debug('rac/building ' + JSON.stringify(building));
      this.building = building.projects;
      this.built.fire(building);
    });
    try {
      await client.start();
      return true;
    } catch (error) {
      if (this.client !== client) return false;
      this.client = undefined;
      this.failed('RaC server startup failed. ' + String(error));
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
        this.output.debug('Retrying ' + operation.operation + ' after the graph changed.');
        if (this.graph.version !== version) continue;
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
    this.built.dispose();
    if (!client) return;
    const launcher = client.serverProcess;
    await client.stop(10000).catch(() => undefined);
    if (launcher && this.mode === 'container' && launcher.exitCode === null && launcher.signalCode === null) {
      await new Promise<void>(resolve => {
        const done = () => { clearTimeout(timer); launcher.off('exit', done); resolve(); };
        const timer = setTimeout(done, 30000);
        launcher.once('exit', done);
      });
    }
  }
}
