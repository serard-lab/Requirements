// The extension side of the RaC diagram: it starts the GLSP server in the extension host, opens the diagram
// in a webview and keeps the diagram and the C# editors in step.
import 'reflect-metadata';
import { CenterAction, LogLevel, SelectAction, ServerModule, createAppModule } from '@eclipse-glsp/server/node';
import { GlspVscodeConnector, NodeGlspVscodeServer, WebviewEndpoint } from '@eclipse-glsp/vscode-integration/node';
import * as vscode from 'vscode';
import { DesignGraph, RacDiagramModule, RacElementFilter, RacElkLayoutModule, RacLayoutConfigurator, conceptOf, designOf, designPrefix, host, known, nodeId } from './server';
import { Workspace } from './workspace';

// eslint-disable-next-line @typescript-eslint/no-require-imports
const { parseView, specOf, viewId } = require('../diagram');

interface Diagram { client: string; panel: vscode.WebviewPanel; endpoint: WebviewEndpoint }

export function activate(context: vscode.ExtensionContext, output: vscode.LogOutputChannel) {
  const server = new NodeGlspVscodeServer({
    clientId: 'rac', clientName: 'rac',
    serverModules: [
      createAppModule({ logLevel: LogLevel.warn, fileLog: false, consoleLog: true }),
      new ServerModule().configureDiagramModule(new RacDiagramModule(), new RacElkLayoutModule({
        algorithms: ['layered', 'rectpacking'], layoutConfigurator: RacLayoutConfigurator, elementFilter: RacElementFilter }))
    ]
  });
  const connector = new GlspVscodeConnector({ server, logging: false });
  const started = server.start();
  context.subscriptions.push(server, connector);

  let diagram: Diagram | undefined;
  let count = 0;
  let watcher: vscode.Disposable | undefined;
  const status = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Left);
  status.command = 'rac.check';
  context.subscriptions.push(status, { dispose: () => { diagram?.panel.dispose(); watcher?.dispose(); host.workspace?.dispose(); } });

  const send = (action: object) => diagram?.endpoint.sendMessage({ clientId: diagram.client, action: action as SelectAction });
  const title = (id: string) => {
    const chosen = parseView(id);
    if (!chosen) return 'RaC · ' + (id.split(':').slice(1).join(':') || id);
    return 'RaC · ' + chosen.spec + (chosen.mode === 'map' ? ' · relation map'
      : ' · lanes' + [chosen.relation, chosen.from, chosen.to].filter(Boolean).map(part => ' · ' + part).join(''));
  };
  host.focused = (client, id) => {
    host.focus.set(client, id);
    if (diagram?.client === client) diagram.panel.title = title(id);
  };

  function report(): void {
    const workspace = host.workspace;
    // A server that starts with VS Code shows its progress before any diagram opens.
    if (!workspace) return status.hide();
    const live = workspace.live?.graph, outdated = workspace.outdatedTests;
    status.text = workspace.running ? '$(sync~spin) RaC: checks running'
      : !workspace.live ? '$(lock) RaC: read-only'
      : !live ? '$(sync~spin) RaC: starting server (' + workspace.live.mode + ')'
      : live?.state === 'building' ? '$(sync~spin) RaC: building ' + live.framework
      : live?.state === 'loading' ? '$(sync~spin) RaC: reading the sources'
      : live?.state === 'failed' ? '$(error) RaC: the server cannot read the sources'
      : workspace.live.building.length ? '$(sync~spin) RaC: building ' + workspace.live.building.join(', ')
      : outdated ? '$(warning) RaC: ' + outdated + (outdated === 1 ? ' test' : ' tests') + ' with stale results'
      : '$(pass) RaC: results current';
    status.command = workspace.serving ? 'rac.check' : 'rac.showOutput';
    status.tooltip = workspace.serving ? 'Run the RaC checks that rebuild the trace' : workspace.unavailable + '\nShow RaC output';
    status.show();
  }

  // The server can start with VS Code while a first diagram opens: both wait for the same binding, which has loaded the
  // trace and started the server by then. A binding that fails is tried again on the next request.
  let binding: { folder: string; workspace: Promise<Workspace> } | undefined;
  function bind(folder: vscode.WorkspaceFolder): Promise<Workspace> {
    const key = folder.uri.toString();
    if (binding?.folder === key) return binding.workspace;
    const workspace = connect(folder).catch(error => {
      if (binding?.workspace === workspace) binding = undefined;
      throw error;
    });
    binding = { folder: key, workspace };
    return workspace;
  }

  async function connect(folder: vscode.WorkspaceFolder): Promise<Workspace> {
    watcher?.dispose();
    host.workspace?.dispose();
    output.info('Workspace: ' + folder.uri.fsPath);
    const workspace = host.workspace = new Workspace(folder, output, context.extensionMode === vscode.ExtensionMode.Test);
    const files = vscode.workspace.createFileSystemWatcher(new vscode.RelativePattern(folder, '.rac/trace.net*.json'));
    let timer: NodeJS.Timeout | undefined;
    const reload = () => { clearTimeout(timer); timer = setTimeout(() => workspace.load(), 400); };
    files.onDidChange(reload);
    files.onDidCreate(reload);
    const change = workspace.onChange(() => {
      report();
      if (diagram) connector.dispatchAction({ kind: 'racRefresh' }, diagram.client);
    });
    // A saved traced source is compared with the trace again: it is stale until the checks have run,
    // and current again when an edit is undone.
    const saved = vscode.workspace.onDidSaveTextDocument(document => {
      const file = vscode.workspace.asRelativePath(document.uri, false).replaceAll('\\', '/');
      if (!workspace.trace?.sources[file] && !workspace.live?.graph?.sites.some(site => site.file === file)) return;
      reload();
      if (vscode.workspace.getConfiguration('rac', folder.uri).get<string>('checks', 'afterSave') === 'afterSave') workspace.check(2000);
    });
    watcher = vscode.Disposable.from(files, change, saved, workspace.onStatus(report), { dispose: () => clearTimeout(timer) });
    await workspace.load();
    await workspace.start();
    return workspace;
  }

  // Diagram to source: a selected box reveals its declaration without taking the keyboard.
  context.subscriptions.push(connector.onSelectionUpdate(selection => {
    const selected = selection.selectedElementsIDs ?? [];
    const id = selected.length === 1 && conceptOf(selected[0]);
    if (!id || !diagram?.panel.active || !vscode.workspace.getConfiguration('rac').get('followSelection', true)) return;
    host.workspace?.reveal(id, host.column, 'follow');
  }));
  // Source to diagram: the concept under the cursor, in C# or on a PHP declaration, is selected and centred when it is
  // drawn. A PHP declaration reads its scaffold first: a later cursor move overtakes it.
  let moves = 0;
  context.subscriptions.push(vscode.window.onDidChangeTextEditorSelection(async event => {
    if (!diagram || event.kind === undefined || event.kind === vscode.TextEditorSelectionChangeKind.Command) return;
    if (!vscode.workspace.getConfiguration('rac').get('followSelection', true)) return;
    const move = ++moves;
    const id = await host.workspace?.locate(event.textEditor.document, event.selections[0].active);
    if (!id || move !== moves) return;
    const element = nodeId(id);
    send(SelectAction.create({ selectedElementsIDs: [element], deselectedElementsIDs: true }));
    send(CenterAction.create([element], { animate: true, retainZoom: true }));
  }));
  context.subscriptions.push(vscode.commands.registerCommand('rac.check', () => {
    if (!host.workspace) return vscode.window.showInformationMessage('Open a RaC diagram first.');
    host.workspace.output.show(true);
    host.workspace.check();
  }));
  const operation = (name: string, action: () => object) =>
    context.subscriptions.push(vscode.commands.registerCommand(name, () => diagram && connector.dispatchAction(action() as SelectAction, diagram.client)));
  // Laying out again forgets the positions of the view on screen.
  context.subscriptions.push(vscode.commands.registerCommand('rac.layout', () => {
    if (!diagram) return;
    host.workspace?.layout.forget(host.focus.get(diagram.client) ?? '');
    connector.dispatchAction({ kind: 'layout', isOperation: true } as never, diagram.client);
  }));
  context.subscriptions.push(vscode.commands.registerCommand('rac.fit', () => send({ kind: 'fit', elementIds: [], animate: true, padding: 24 })));

  async function open(folder: vscode.WorkspaceFolder, id: string | undefined, column: vscode.ViewColumn | undefined) {
    await started;
    const workspace = await bind(folder);
    await ready(workspace);
    const shown = workspace.effective();
    if (!shown) return workspace.warn('No RaC trace in this workspace. ' + workspace.unavailable);
    output.info('Opening diagram for ' + (id ?? 'the default specification') +
      (workspace.serving ? ' using the live graph.' : ' using the saved trace. ' + workspace.unavailable));
    const focus = id && known(shown, id) ? id : shown.nodes.find(node => node.kind === 'spec')?.id ?? '';
    host.column = column ?? host.column;
    if (diagram) {
      diagram.panel.reveal(undefined, true);
      connector.dispatchAction({ kind: 'racFocus', elementId: nodeId(focus) } as never, diagram.client);
      return diagram;
    }
    const opened = createPanel(folder, focus);
    if (!workspace.serving && workspace.stale && vscode.workspace.getConfiguration('rac', folder.uri).get<string>('checks', 'afterSave') !== 'manual')
      workspace.check();
    return opened;
  }

  // A view of the designs of a system workspace, drawn from its design session: it needs no trace of the specifications.
  async function openDesign(folder: vscode.WorkspaceFolder, view: string, graph: (view: string) => DesignGraph | undefined) {
    await started;
    host.design = graph;
    const focus = designPrefix + view;
    if (diagram) {
      diagram.panel.reveal(undefined, true);
      connector.dispatchAction({ kind: 'racFocus', view: focus } as never, diagram.client);
      return diagram;
    }
    return createPanel(folder, focus);
  }

  // The open diagram draws the views of the designs again, after the design session derived them again.
  function refreshDesign(): void {
    if (diagram && designOf(host.focus.get(diagram.client) ?? '') !== undefined) connector.dispatchAction({ kind: 'racRefresh' } as never, diagram.client);
  }

  function createPanel(folder: vscode.WorkspaceFolder, focus: string): Diagram {
    const client = 'rac_' + count++;
    host.focus.set(client, focus);
    const panel = vscode.window.createWebviewPanel('rac.diagram', title(focus),
      { viewColumn: vscode.ViewColumn.Beside, preserveFocus: true },
      { enableScripts: true, retainContextWhenHidden: true,
        localResourceRoots: [vscode.Uri.joinPath(context.extensionUri, 'dist')] });
    const uri = vscode.Uri.joinPath(folder.uri, '.rac');
    const endpoint = new WebviewEndpoint({ webviewPanel: panel, messenger: connector.messenger,
      diagramIdentifier: { clientId: client, diagramType: 'rac', uri: encodeURIComponent(uri.toString()) } });
    connector.registerClient({ clientId: client, diagramType: 'rac', document: { uri, dispose: () => undefined },
      webviewEndpoint: endpoint });
    const asset = (name: string) => panel.webview.asWebviewUri(vscode.Uri.joinPath(context.extensionUri, 'dist', name));
    const csp = ["default-src 'none'", 'img-src ' + panel.webview.cspSource + ' data:',
      'font-src ' + panel.webview.cspSource + ' data:', 'style-src ' + panel.webview.cspSource + " 'unsafe-inline'",
      'script-src ' + panel.webview.cspSource].join('; ');
    panel.webview.html = '<!DOCTYPE html><html lang="en"><head><meta charset="UTF-8">' +
      '<meta http-equiv="Content-Security-Policy" content="' + csp + '">' +
      '<meta name="viewport" content="width=device-width, height=device-height">' +
      '<link rel="stylesheet" href="' + asset('glsp-webview.css') + '"></head>' +
      '<body><div id="' + client + '_container" class="rac-diagram" style="height:100%"></div>' +
      '<script src="' + asset('glsp-webview.js') + '"></script></body></html>';
    diagram = { client, panel, endpoint };
    panel.onDidDispose(() => {
      diagram = undefined;
      host.focus.delete(client);
      host.layout.delete(client);
      host.models.delete(client);
      report();
    });
    report();
    return diagram;
  }

  // The first graph of a server that is starting, so that the diagram opens on it and knows the rules of its edits.
  async function ready(workspace: Workspace): Promise<void> {
    const live = workspace.live;
    if (!live || live.ready || live.graph?.state === 'failed') return;
    // With a trace to show, the diagram does not wait long: the live graph replaces it when it comes.
    const patience = workspace.trace ? 20000 : 180000;
    await vscode.window.withProgress({ location: vscode.ProgressLocation.Window, title: 'RaC: reading the specifications' }, () =>
      new Promise<void>(resolve => {
        const done = () => { clearTimeout(timer); change.dispose(); resolve(); };
        const timer = setTimeout(done, patience);
        const change = live.onChange(graph => { if (graph.state === 'ready' || graph.state === 'failed') done(); });
      }));
  }

  // RaC: Rename Concept, from a C# editor: the server renames the symbol and every reference, as from the diagram.
  async function renameAt(editor: vscode.TextEditor): Promise<void> {
    const folder = vscode.workspace.getWorkspaceFolder(editor.document.uri);
    if (!folder) return;
    const workspace = await bind(folder);
    await ready(workspace);
    if (!workspace.serving) return workspace.warn(workspace.unavailable);
    const id = workspace.at(editor.document, editor.selection.active);
    const node = id ? workspace.concept(id) : undefined;
    if (!id || !node) return void vscode.window.showInformationMessage('Place the cursor on a RaC concept, such as a requirement or a feature.');
    const name = await vscode.window.showInputBox({ title: 'Rename ' + node.kind + ' ' + node.name, value: node.name,
      validateInput: value => /^[A-Za-z_][A-Za-z0-9_]*$/.test(value) ? undefined : 'Use a C# identifier.' });
    if (!name || name === node.name) return;
    const outcome = await workspace.rename(id, name);
    if (outcome.refusal) workspace.warn(outcome.refusal);
  }

  // Switch the open diagram to the specification of its focus, drawn as it is, as a relation map or as lanes.
  function show(mode: 'spec' | 'map' | 'lanes'): void {
    if (!diagram) return;
    const spec = specOf(host.focus.get(diagram.client) ?? '');
    const focus = mode === 'spec' ? spec : viewId(mode, spec);
    diagram.panel.reveal(undefined, true);
    connector.dispatchAction({ kind: 'racFocus', view: focus } as never, diagram.client);
  }

  // Loads the trace of a folder and starts its RaC server, without a diagram.
  const prepare = (folder: vscode.WorkspaceFolder) => bind(folder);

  return { open, openDesign, refreshDesign, show, renameAt, prepare, get diagram() { return diagram; }, host, connector, nodeId };
}
