// The extension side of the RaC diagram: it starts the GLSP server in the extension host, opens the diagram
// in a webview and keeps the diagram and the C# editors in step.
import 'reflect-metadata';
import { configureELKLayoutModule } from '@eclipse-glsp/layout-elk';
import { CenterAction, LogLevel, SelectAction, ServerModule, createAppModule } from '@eclipse-glsp/server/node';
import { GlspVscodeConnector, NodeGlspVscodeServer, WebviewEndpoint } from '@eclipse-glsp/vscode-integration/node';
import * as vscode from 'vscode';
import { RacDiagramModule, RacElementFilter, RacLayoutConfigurator, conceptOf, host, known, nodeId } from './server';
import { Workspace } from './workspace';

// eslint-disable-next-line @typescript-eslint/no-require-imports
const { parseView, specOf, viewId } = require('../diagram');

interface Diagram { client: string; panel: vscode.WebviewPanel; endpoint: WebviewEndpoint }

export function activate(context: vscode.ExtensionContext) {
  const server = new NodeGlspVscodeServer({
    clientId: 'rac', clientName: 'rac',
    serverModules: [
      createAppModule({ logLevel: LogLevel.warn, fileLog: false, consoleLog: true }),
      new ServerModule().configureDiagramModule(new RacDiagramModule(), configureELKLayoutModule({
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
    if (!workspace || !diagram) return status.hide();
    status.text = workspace.running ? '$(sync~spin) RaC: checks running'
      : workspace.pending ? '$(circle-large-outline) RaC: edits pending checks'
      : workspace.stale ? '$(warning) RaC: trace is stale' : '$(pass) RaC: trace is current';
    status.tooltip = 'Run the RaC checks that rebuild the trace';
    status.show();
  }

  async function bind(folder: vscode.WorkspaceFolder): Promise<Workspace> {
    if (host.workspace?.folder.uri.toString() === folder.uri.toString()) return host.workspace;
    watcher?.dispose();
    host.workspace?.dispose();
    const workspace = host.workspace = new Workspace(folder);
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
      if (workspace.trace?.sources[file]) reload();
    });
    watcher = vscode.Disposable.from(files, change, saved, { dispose: () => clearTimeout(timer) });
    await workspace.load();
    return workspace;
  }

  // Diagram to source: a selected box reveals its declaration without taking the keyboard.
  context.subscriptions.push(connector.onSelectionUpdate(selection => {
    const selected = selection.selectedElementsIDs ?? [];
    const id = selected.length === 1 && conceptOf(selected[0]);
    if (!id || !diagram?.panel.active || !vscode.workspace.getConfiguration('rac').get('followSelection', true)) return;
    host.workspace?.reveal(id, host.column, true);
  }));
  // Source to diagram: the concept under the cursor is selected and centred when it is drawn.
  context.subscriptions.push(vscode.window.onDidChangeTextEditorSelection(event => {
    if (!diagram || event.kind === undefined || event.kind === vscode.TextEditorSelectionChangeKind.Command) return;
    if (!vscode.workspace.getConfiguration('rac').get('followSelection', true)) return;
    const id = host.workspace?.at(event.textEditor.document, event.selections[0].active);
    if (!id) return;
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
  operation('rac.layout', () => ({ kind: 'layout', isOperation: true }));
  context.subscriptions.push(vscode.commands.registerCommand('rac.fit', () => send({ kind: 'fit', elementIds: [], animate: true, padding: 24 })));

  async function open(folder: vscode.WorkspaceFolder, id: string | undefined, column: vscode.ViewColumn | undefined) {
    await started;
    const workspace = await bind(folder);
    if (!workspace.trace) return void vscode.window.showInformationMessage('No RaC trace in this workspace. Run the RaC checks first.');
    const focus = id && known(workspace.effective(), id) ? id : workspace.trace.nodes.find(node => node.kind === 'spec')?.id ?? '';
    host.column = column ?? host.column;
    if (diagram) {
      diagram.panel.reveal(undefined, true);
      connector.dispatchAction({ kind: 'racFocus', elementId: nodeId(focus) } as never, diagram.client);
      return diagram;
    }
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
    if (workspace.stale && vscode.workspace.getConfiguration('rac', folder.uri).get<string>('checks', 'afterDiagramEdit') !== 'manual')
      workspace.check();
    return diagram;
  }

  // Switch the open diagram to the specification of its focus, drawn as it is, as a relation map or as lanes.
  function show(mode: 'spec' | 'map' | 'lanes'): void {
    if (!diagram) return;
    const spec = specOf(host.focus.get(diagram.client) ?? '');
    const focus = mode === 'spec' ? spec : viewId(mode, spec);
    diagram.panel.reveal(undefined, true);
    connector.dispatchAction({ kind: 'racFocus', view: focus } as never, diagram.client);
  }

  return { open, show, get diagram() { return diagram; }, host, connector, nodeId };
}
