'use strict';
// The design path in VS Code: rac design serve derives the designs of a system workspace from its SysML files, unsaved
// text included, and this file shows its views, navigates the trace of a requirement to the code and the tests and back,
// and applies an edit that the user reviewed, a rename or a new type or multiplicity of a feature, as one edit, which one
// undo takes back.
const vscode = require('vscode');
const path = require('node:path');
const fs = require('node:fs');
const model = require('./design-model');
const {Connection} = require('./design-rpc');
const {workspace, window, Uri, Range, Position, Location} = vscode;

// rac in .rac/bin first, as Initialize-Rac.ps1 puts it there, then on PATH. RAC_EXECUTABLE names a build of RaC.Cli
// instead: an executable, or rac.dll to run with dotnet. The same rule as the RaC server of the diagram.
function findRac(root) {
  const chosen = process.env.RAC_EXECUTABLE;
  if (chosen) return chosen.endsWith('.dll') ? {command: 'dotnet', args: [chosen]} : {command: chosen, args: []};
  const local = path.join(root, '.rac', 'bin', process.platform === 'win32' ? 'rac.exe' : 'rac');
  return {command: fs.existsSync(local) ? local : 'rac', args: []};
}

// The folder that the rac container mounts, when rac.server says that the server runs there, or nothing for the host. auto
// follows the platforms of the rac target in the rac.toolchain.json above the system workspace, as the diagram does:
// windows means the host, linux the container. Without a rac.toolchain.json, the host.
function serverMode(root) {
  let folder = root;
  while (!fs.existsSync(path.join(folder, 'rac.toolchain.json'))) {
    if (path.dirname(folder) === folder) return undefined;
    folder = path.dirname(folder);
  }
  const chosen = workspace.getConfiguration('rac', Uri.file(root)).get('server', 'auto');
  if (chosen !== 'auto') return chosen === 'container' ? folder : undefined;
  try {
    const platforms = JSON.parse(fs.readFileSync(path.join(folder, 'rac.toolchain.json'), 'utf8'))?.targets?.rac?.platforms ?? ['linux'];
    return platforms[0] === 'windows' && process.platform === 'win32' ? undefined : folder;
  } catch {
    return folder;
  }
}

// A file URI of the server as VS Code keys its documents: rac writes C: where VS Code writes c%3A.
const asUri = value => Uri.file(Uri.parse(value).fsPath);
const position = ({line, character}) => new Position(line, character);
const range = ({start, end}) => new Range(position(start), position(end));
const location = ({uri, range: where}) => new Location(asUri(uri), range(where));

// One system workspace and its server: the open SysML files go to the server as the editor holds them.
class DesignSession {
  constructor(manifest, output) {
    this.manifest = manifest;
    this.root = path.dirname(path.dirname(manifest));
    this.output = output;
    this.state = undefined;
    this.listeners = new Set();
    this.diagnostics = vscode.languages.createDiagnosticCollection('rac-design');
    this.subscriptions = [this.diagnostics];
  }

  // What the server reads: the SysML files, the manifest and the refinement files of the workspace.
  owns(document) {
    if (document.uri.scheme !== 'file') return false;
    const file = document.uri.fsPath;
    const relative = path.relative(this.root, file);
    return !relative.startsWith('..') && !path.isAbsolute(relative) && /\.(sysml|yaml|design\.uml)$/.test(file);
  }

  async start() {
    const {command, args} = findRac(this.root);
    const container = serverMode(this.root);
    const serve = [...args, 'design', 'serve', this.manifest, ...(container ? ['--target', 'rac', '--workspace', container] : [])];
    this.output.info('> ' + [command, ...serve].join(' '));
    if (container) this.output.info('rac design serve runs in the rac container, which builds rac first: the first start can take several minutes.');
    const connection = this.connection = new Connection(command, serve, this.root, this.output, container && model.mountedUris(Uri.file(container).toString()));
    connection.on('design/changed', state => {
      this.state = state;
      this.output.debug('Designs v' + state.version + ': ' + state.state + ', ' + state.views.length + ' views.');
      for (const listener of this.listeners) listener(state);
    });
    connection.on('textDocument/publishDiagnostics', ({uri, diagnostics}) => this.diagnostics.set(asUri(uri), diagnostics.map(diagnostic => {
      const shown = new vscode.Diagnostic(range(diagnostic.range), diagnostic.message, diagnostic.severity - 1);
      shown.code = diagnostic.code;
      shown.source = diagnostic.source;
      return shown;
    })));
    await connection.request('initialize', {processId: process.pid, rootUri: Uri.file(this.root).toString(), capabilities: {}});
    connection.notify('initialized', {});
    const opened = document => this.owns(document) && connection.notify('textDocument/didOpen',
      {textDocument: {uri: document.uri.toString(), languageId: 'sysml', version: document.version, text: document.getText()}});
    workspace.textDocuments.forEach(opened);
    this.subscriptions.push(
      workspace.onDidOpenTextDocument(opened),
      workspace.onDidChangeTextDocument(({document}) => this.owns(document) && connection.notify('textDocument/didChange',
        {textDocument: {uri: document.uri.toString(), version: document.version}, contentChanges: [{text: document.getText()}]})),
      workspace.onDidCloseTextDocument(document => this.owns(document) && connection.notify('textDocument/didClose', {textDocument: {uri: document.uri.toString()}})),
      workspace.onDidSaveTextDocument(document => this.owns(document) && connection.notify('workspace/didChangeWatchedFiles', {changes: [{uri: document.uri.toString(), type: 2}]})));
  }

  request(method, params) { return this.connection.request(method, params); }

  onChanged(listener) {
    this.listeners.add(listener);
    if (this.state) listener(this.state);
    return {dispose: () => this.listeners.delete(listener)};
  }

  async dispose() {
    for (const subscription of this.subscriptions) subscription.dispose();
    await this.connection?.dispose();
  }
}

// The manifest of the system workspace: the one of the active file's workspace, the only one, or the one the user picks.
async function pickManifest() {
  const found = [];
  for (const uri of await workspace.findFiles('**/plans.yaml', '**/{node_modules,bin,obj,.rac}/**', 50)) {
    try {
      if (model.isManifest(Buffer.from(await workspace.fs.readFile(uri)).toString('utf8'))) found.push(uri);
    } catch { /* unreadable: not a manifest */ }
  }
  const active = window.activeTextEditor?.document.uri.fsPath;
  const near = active && found.filter(uri => active.startsWith(path.dirname(path.dirname(uri.fsPath)) + path.sep));
  if (near?.length === 1) return near[0].fsPath;
  if (found.length <= 1) return found[0]?.fsPath;
  const picked = await window.showQuickPick(found.map(uri => ({label: workspace.asRelativePath(uri), uri})), {title: 'RaC · Which system workspace?'});
  return picked?.uri.fsPath;
}

// diagrams: the diagram editor of the extension, which draws a view of the designs as boxes that it lays out itself.
function activate(context, output, diagrams) {
  const sessions = new Map();
  context.subscriptions.push({dispose: () => { for (const session of sessions.values()) session.then(each => each.dispose()); }});

  // The session of a manifest, started once and shared by the views, the trace and the renames.
  async function session(manifest) {
    manifest ??= await pickManifest();
    if (!manifest) {
      window.showInformationMessage('No system workspace here: RaC looks for a plans.yaml that gives a schema and a system, such as models/plans.yaml.');
      return;
    }
    if (!sessions.has(manifest)) {
      const started = new DesignSession(manifest, output);
      sessions.set(manifest, started.start().then(() => started, error => {
        sessions.delete(manifest);
        throw error;
      }));
    }
    return sessions.get(manifest);
  }

  async function guarded(action) {
    try {
      return await action();
    } catch (error) {
      output.error(String(error?.message ?? error));
      window.showErrorMessage('RaC: ' + (error?.message ?? error));
    }
  }

  async function open(where) {
    const shown = location(where);
    await window.showTextDocument(shown.uri, {selection: shown.range, preview: true});
  }

  // RaC: Open Design Views: the views of the designs, rendered again whenever the server derives them again.
  let panel;
  context.subscriptions.push(vscode.commands.registerCommand('rac.designViews', () => guarded(async () => {
    const current = await session();
    if (!current) return;
    if (panel) return panel.reveal(vscode.ViewColumn.Beside);
    panel = window.createWebviewPanel('rac.designViews', 'RaC Designs', vscode.ViewColumn.Beside, {enableScripts: false});
    const {vector} = require('./dist/render.cjs');
    const show = state => {
      const svgs = new Map();
      for (const view of state.views) {
        try { svgs.set(view.name, vector(view.text)); } catch (error) { output.debug('Cannot render ' + view.name + ': ' + error.message); }
      }
      panel.webview.html = model.viewsHtml(state, svgs, panel.webview.cspSource);
    };
    const listening = current.onChanged(show);
    if (!current.state) show(await current.request('design/views', null));
    panel.onDidDispose(() => { listening.dispose(); panel = undefined; });
  })));

  // RaC: Draw Design View: a view of the designs in the diagram editor, drawn again whenever the server derives them again.
  // A sequence has no boxes to lay out: the design views show it.
  const redrawn = new WeakSet();
  context.subscriptions.push(vscode.commands.registerCommand('rac.designDiagram', name => guarded(async () => {
    const current = await session();
    if (!current) return;
    const state = current.state ?? await current.request('design/views', null);
    const views = state.views.filter(view => view.graph);
    if (!views.length) return window.showInformationMessage('The designs have no view to draw: ' + (state.message ?? 'derive them first.'));
    const view = name ? views.find(each => each.name === name) : (await window.showQuickPick(views.map(each => ({label: each.name, description: each.kind, view: each})),
      {title: 'RaC · Which view of the designs?'}))?.view;
    if (!view) return;
    const editor = diagrams();
    if (!redrawn.has(current)) {
      redrawn.add(current);
      current.subscriptions.push(current.onChanged(() => editor.refreshDesign()));
    }
    const folder = workspace.getWorkspaceFolder(Uri.file(current.manifest)) ?? workspace.workspaceFolders?.[0];
    await editor.openDesign(folder, view.name, shown => (current.state ?? state).views.find(each => each.name === shown)?.graph);
  })));

  // RaC: Show Requirement Trace: from a SysML element to its requirement, its design, its code and its tests; from an ID
  // in code or in a test, back to the element of the system.
  context.subscriptions.push(vscode.commands.registerCommand('rac.designTrace', () => guarded(async () => {
    const editor = window.activeTextEditor;
    if (!editor) return;
    const current = await session();
    if (!current) return;
    const {document, selection: {active}} = editor;
    let requirements = [];
    if (current.owns(document)) {
      const at = await current.request('design/at', {textDocument: {uri: document.uri.toString()}, position: {line: active.line, character: active.character}});
      requirements = at?.requirements ?? [];
      if (!requirements.length) {
        const design = (at?.design ?? []).filter(item => item.location);
        if (!design.length) return window.showInformationMessage('Nothing of the trace is here: place the cursor on a requirement, a verification case, what satisfies one, or an element with a design.');
        const picked = await window.showQuickPick(design.map(item => ({label: item.target.slice(item.target.indexOf('#') + 1), description: item.role, item})), {title: 'RaC · ' + (at.element.name ?? at.element.identity)});
        if (picked) await open(picked.item.location);
        return;
      }
    } else {
      const id = model.idAt(document.lineAt(active.line).text, active.character);
      if (!id) return window.showInformationMessage('Place the cursor on an ID of the system, such as SAGA:OP-HANDLE or SAGA:AC-RETRY-001.');
      const element = await current.request('design/locate', {id});
      if (!element) return window.showInformationMessage(id + ' is not in the system.');
      if (!['requirement', 'verification'].includes(element.keyword)) return open(element.location);
      requirements = [id];
    }
    const trace = await current.request('design/trace', {id: requirements[0]});
    const items = model.traceItems(trace);
    const picked = await window.showQuickPick(items.map(item => ({label: item.label, description: item.description, detail: item.group, item})),
      {title: 'RaC · Trace of ' + trace.requirement.id, matchOnDescription: true});
    if (picked) await open(picked.item.location);
  })));

  // The element under the cursor of a SysML file of the system, with its session, or nothing when there is none.
  async function elementAt() {
    const editor = window.activeTextEditor;
    if (!editor) return;
    const current = await session();
    if (!current || !current.owns(editor.document)) {
      window.showInformationMessage('Place the cursor on a named element of a SysML file of the system.');
      return;
    }
    const {active} = editor.selection;
    const at = await current.request('design/at', {textDocument: {uri: editor.document.uri.toString()}, position: {line: active.line, character: active.character}});
    if (!at?.element?.name) {
      window.showInformationMessage('This element has no name: place the cursor on the name of an element.');
      return;
    }
    return {current, element: at.element};
  }

  // A proposal of the server, shown for review: nothing changes until the user applies it, as one edit that one undo
  // takes back, and only while the proposal is still the one that the current text gives.
  async function review(current, proposal) {
    const choice = await window.showInformationMessage(proposal.title, {modal: true, detail: model.proposalDetail(proposal)}, 'Apply');
    if (choice !== 'Apply') return;
    const confirmed = await current.request('design/confirm', {token: proposal.token});
    if (!confirmed.current) return window.showWarningMessage('Nothing was changed. ' + confirmed.reason);
    const edit = new vscode.WorkspaceEdit();
    for (const [uri, edits] of Object.entries(proposal.edit.changes))
      for (const each of edits) edit.replace(asUri(uri), range(each.range), each.newText, {label: proposal.title, needsConfirmation: false});
    if (!await workspace.applyEdit(edit)) return window.showWarningMessage('VS Code did not apply the edit.');
    output.info(proposal.title + ': ' + model.proposalDetail(proposal).split('\n')[0] + ' The files are not saved.');
  }

  // An edit of the element under the cursor that the server proposes from one value that the user gives.
  function editCommand(command, method, field, ask) {
    context.subscriptions.push(vscode.commands.registerCommand(command, () => guarded(async () => {
      const found = await elementAt();
      if (!found) return;
      const asked = ask(found.element);
      const value = await window.showInputBox(asked);
      if (!value || value === asked.value) return;
      await review(found.current, await found.current.request(method, {id: found.element.identity, [field]: value}));
    })));
  }

  // RaC: Rename System Element: every place that names the element follows, and its persistent ID stays.
  editCommand('rac.designRename', 'design/rename', 'name', element =>
    ({title: 'RaC · Rename ' + element.name, value: element.name, prompt: 'The persistent ID stays: only the name changes, wherever the system names it.'}));

  // RaC: Change Type of System Feature: the definition that types an attribute, an item or a part.
  editCommand('rac.designRetype', 'design/retype', 'type', element =>
    ({title: 'RaC · Type of ' + element.name, prompt: 'A definition of the system or of its libraries, such as String or ScalarValues::Integer.'}));

  // RaC: Change Multiplicity of System Feature: how many values a feature holds.
  editCommand('rac.designMultiplicity', 'design/multiplicity', 'multiplicity', element =>
    ({title: 'RaC · Multiplicity of ' + element.name, prompt: 'Such as 0..1 for an optional value, 1..* or * for a list, or 1.'}));

  return {session};
}

module.exports = {activate, Connection, findRac};
