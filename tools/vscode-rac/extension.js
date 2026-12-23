'use strict';
const vscode = require('vscode');
const {execFile} = require('node:child_process');
const path = require('node:path');
const fs = require('node:fs');
const crypto = require('node:crypto');
const {diagram, verification} = require('./diagram');
const graph = require('./trace');
const {workspace, window, languages, Uri, Location, Position} = vscode;

// The folder whose RaC server starts with VS Code: the first trusted local folder that holds RaC.slnx or a trace, unless
// rac.startServer waits for a diagram. Tests start their own server, with their own settings.
function startupFolder(context) {
  if (context.extensionMode === vscode.ExtensionMode.Test || !workspace.isTrusted) return;
  return workspace.workspaceFolders?.find(folder => {
    if (folder.uri.scheme !== 'file') return false;
    if (workspace.getConfiguration('rac', folder.uri).get('startServer', 'onStartup') !== 'onStartup') return false;
    if (fs.existsSync(path.join(folder.uri.fsPath, 'RaC.slnx'))) return true;
    try {
      return fs.readdirSync(path.join(folder.uri.fsPath, '.rac')).some(name => /^trace\.net[\w.]*\.json$/.test(name));
    } catch { return false; }
  });
}

// The traces of the folder, .rac/trace.net*.json, read from .rac itself: a search of the workspace would walk the whole
// tree, which takes seconds while VS Code starts.
async function traceFiles(folder) {
  const directory = Uri.joinPath(folder.uri, '.rac');
  try {
    return (await workspace.fs.readDirectory(directory))
      .filter(([name, type]) => type === vscode.FileType.File && /^trace\.net[\w.]*\.json$/.test(name))
      .map(([name]) => Uri.joinPath(directory, name));
  } catch { return []; }
}

async function locate(document, position) {
  const folder = workspace.getWorkspaceFolder(document.uri);
  if (!folder) return;
  const file = workspace.asRelativePath(document.uri, false).replaceAll('\\', '/');
  if (!file.startsWith('examples/') && !file.startsWith('tests/')) return;
  const traces = await traceFiles(folder);
  const all = await Promise.all(traces.map(async uri => {
    const raw = Buffer.from(await workspace.fs.readFile(uri)).toString('utf8');
    return {uri, raw, trace: JSON.parse(raw)};
  }));
  const latest = all.filter(t => t.trace.schema === 2).sort((a, b) => b.trace.started.localeCompare(a.trace.started))[0];
  if (!latest) return;
  const read = relative => workspace.fs.readFile(Uri.joinPath(folder.uri, relative)).then(data => Buffer.from(data).toString('utf8'));
  const id = document.languageId === 'php'
    ? await graph.phpLocate(latest.trace, file, document.getText().split(/\r?\n/), position.line, read)
    : graph.at(latest.trace, file, position.line, position.character);
  if (id) return {...latest, folder, id};
}

async function resolve(document, position) {
  const range = document.getWordRangeAtPosition(position);
  if (!range) return;
  const word = document.getText(range);
  const concept = await locate(document, position);
  if (!concept) return;
  const {uri, raw, trace, folder, id} = concept;
  const files = await currentFiles(folder, trace);
  const stale = !files;
  const offsets = [];
  const links = [];
  if (!stale) {
    for (const {node, site} of graph.definitions(trace, id)) {
      if (!files.has(site.file)) continue;
      links.push({label: node.name, location: new Location(
        Uri.joinPath(folder.uri, site.file), new Position(site.line, site.column))});
    }
    raw.split('\n').forEach((line, index) => {
      if (line.startsWith('      "id":')) offsets.push(index);
    });
    for (const {node, count, index} of graph.results(trace, id)) {
      const result = node.result;
      const label = node.name + ' · ' + result.scope + ' · ' + result.status +
        (count > 1 ? ' × ' + count : '');
      links.push({label, location: new Location(uri, new Position(offsets[index] ?? 0, 0)),
        evidence: true, reason: result.reason});
    }
  }
  return {range, word, links, trace, stale, id, folder, uri, offsets, raw};
}

async function currentFiles(folder, trace) {
  const files = new Map();
  let dirty = false;
  await Promise.all(Object.keys(trace.sources).map(async path => {
    // Limit navigation to C# files inside this workspace, even for an edited report.
    if (!/^(examples|src|tests)\/[\w./-]+\.cs$/.test(path) || path.includes('..')) return;
    const source = Uri.joinPath(folder.uri, path);
    const open = workspace.textDocuments.find(doc => doc.uri.toString() === source.toString());
    if (open?.isDirty) dirty = true;
    try {
      files.set(path, Buffer.from(await workspace.fs.readFile(source)));
    } catch { dirty = true; }
  }));
  if (!dirty && graph.current(trace, files)) return files;
}

function shiftHeld() {
  if (process.platform !== 'win32' || !window.state.focused) return Promise.resolve(false);
  const dotnet = path.join(process.env.ProgramFiles, 'dotnet', 'dotnet.exe');
  return new Promise((resolve, reject) => {
    execFile(dotnet, [path.join(__dirname, 'dist', 'ShiftState.dll')],
      {windowsHide:true, timeout:2500}, (error, output) =>
        error ? reject(error) : resolve(output.trim() === 'down'));
  });
}

async function preview(context, result) {
  const source = diagram(result.trace, result.id);
  const key = crypto.createHash('sha256').update(source).digest('hex');
  const folder = context.globalStorageUri;
  const mermaid = Uri.joinPath(folder, key + '.mmd');
  const {data, width} = await require('./dist/render.cjs').render(source);
  await workspace.fs.createDirectory(folder);
  await workspace.fs.writeFile(mermaid, Buffer.from(source));
  return {png: 'data:image/png;base64,' + data.toString('base64'), mermaid, width};
}

function activate(context) {
  const output = window.createOutputChannel('RaC', {log: true});
  context.subscriptions.push(output, vscode.commands.registerCommand('rac.showOutput', () => output.show(true)));
  const startup = startupFolder(context);
  // The diagram editor is loaded on first use. It works on a stale trace too and shows what is pending.
  let editor;
  const diagrams = () => editor ??= require('./dist/glsp-host.cjs').activate(context, output);
  // The design path: the views, the trace and the edits of a system workspace, from rac design serve.
  const design = require('./design').activate(context, output, diagrams);
  output.info('RaC Links ' + context.extension.packageJSON.version + ' activated. ' +
    (startup ? 'Starting the RaC server of ' + startup.name + '.' : 'Open a diagram to start the RaC server.'));
  const selector = {language: 'csharp', scheme: 'file'};
  context.subscriptions.push(languages.registerHoverProvider(selector, {
    async provideHover(document, position, token) {
      const mode = workspace.getConfiguration('rac', document.uri).get('diagramHover', 'shift');
      if (mode === 'off') return;
      const result = await resolve(document, position);
      if (!result || token.isCancellationRequested) return;
      if (mode === 'shift' && !await shiftHeld()) return;
      if (result.stale) return new vscode.Hover('Stale trace. Rebuild and rerun the checks.', result.range);
      const {png, mermaid, width} = await preview(context, result);
      if (token.isCancellationRequested) return;
      const md = new vscode.MarkdownString();
      md.appendMarkdown('**RaC** · ');
      md.appendText(result.id + ' · ' + result.trace.framework);
      const {summary} = verification(result.trace, result.id);
      if (summary) md.appendText(' · ' + summary);
      md.appendMarkdown('\n\n![RaC relationship diagram](' + png + '|width=' + width + ')\n\n');
      // Keep percent-encoded Windows drive letters out of the command URI's query.
      const resource = Buffer.from(document.uri.toString()).toString('base64url');
      const args = encodeURIComponent(JSON.stringify([{resource, line:position.line, column:position.character}]));
      md.isTrusted = {enabledCommands:['rac.diagram']};
      md.appendMarkdown('[Explore diagram](command:rac.diagram?' + args + ') · [Mermaid source](' + mermaid.toString() + ')');
      return new vscode.Hover(md, result.range);
    }
  }));
  context.subscriptions.push(vscode.commands.registerCommand('rac.diagram', async target => {
    const source = target ? window.visibleTextEditors.find(e => Buffer.from(e.document.uri.toString()).toString('base64url') === target.resource)
      : window.activeTextEditor;
    if (target && (!source || ![target.line, target.column].every(n => Number.isSafeInteger(n) && n >= 0)))
      return window.showInformationMessage('Open the source editor and hover the symbol again.');
    const folder = source && workspace.getWorkspaceFolder(source.document.uri) || workspace.workspaceFolders?.[0];
    if (!folder) return window.showInformationMessage('Open the folder that holds the RaC trace.');
    const position = target ? new Position(target.line, target.column) : source?.selection.active;
    const result = source && position && await locate(source.document, position);
    return diagrams().open(folder, result?.id, source?.viewColumn);
  }));
  // From the editor's context menu: draw the concept under the cursor, opening the diagram when needed.
  context.subscriptions.push(vscode.commands.registerCommand('rac.show', async () => {
    const source = window.activeTextEditor;
    const result = source && await locate(source.document, source.selection.active);
    if (!result) return window.showInformationMessage('This symbol is not in the RaC trace. Run the RaC checks first if it is new.');
    return diagrams().open(result.folder, result.id, source.viewColumn);
  }));
  // RaC: Rename Concept: rac lsp renames the symbol and its references, and says what happens to the stable ID.
  context.subscriptions.push(vscode.commands.registerCommand('rac.rename', async () => {
    const source = window.activeTextEditor;
    if (source) await diagrams().renameAt(source);
  }));
  // The relation map, the traceability lanes and the plain specification of the diagram's specification.
  for (const [command, mode] of [['rac.map', 'map'], ['rac.lanes', 'lanes'], ['rac.spec', 'spec']])
    context.subscriptions.push(vscode.commands.registerCommand(command, async () => {
      if (!editor?.diagram) await vscode.commands.executeCommand('rac.diagram');
      if (!editor?.diagram) return;
      // A diagram that has just opened asks for its model once its webview is ready.
      for (let i = 0; i < 50 && !editor.host.models.has(editor.diagram.client); i++)
        await new Promise(resolve => setTimeout(resolve, 100));
      editor.show(mode);
    }));
  context.subscriptions.push(languages.registerDefinitionProvider(selector, {
    async provideDefinition(document, position) {
      const result = await resolve(document, position);
      if (!result || result.stale) return;
      return result.links.filter(link => link.label !== result.word).map(link => link.location);
    }
  }));
  context.subscriptions.push(vscode.commands.registerCommand('rac.links', async () => {
    const editor = window.activeTextEditor;
    if (!editor) return;
    const result = await resolve(editor.document, editor.selection.active);
    if (!result) return window.showInformationMessage('No RaC trace for this symbol. Run the RaC checks first.');
    if (result.stale) return window.showWarningMessage('Stale trace. Rebuild and rerun the checks.');
    const picked = await window.showQuickPick(result.links, {
      title: (result.stale ? 'Stale trace · ' : '') + 'RaC · ' + result.word
    });
    if (picked) await window.showTextDocument(picked.location.uri, {selection: picked.location.range});
  }));
  context.subscriptions.push(vscode.commands.registerCommand('rac.impact', async () => {
    const editor = window.activeTextEditor;
    if (!editor) return;
    const result = await resolve(editor.document, editor.selection.active);
    if (!result || result.stale || !result.trace.impacts?.[result.id])
      return window.showInformationMessage('No current graph for this symbol. Rebuild and rerun RaC.Checks.');
    const steps = result.trace.impacts[result.id];
    const nodes = new Map(result.trace.nodes.map(n => [n.id, n]));
    const lines = steps.map(({id, relation, via}) => {
      const node = nodes.get(id);
      return [id, node.result?.status, relation && ('via ' + relation + ' → ' + via)].filter(Boolean).join('  ');
    });
    const preview = await workspace.openTextDocument({content: lines.join('\n'), language: 'plaintext'});
    await window.showTextDocument(preview, {viewColumn: vscode.ViewColumn.Beside, preview: true});
  }));
  if (context.extensionMode === vscode.ExtensionMode.Test) return {get diagrams() { return diagrams(); }, design};
  // A start in the container restores and builds first, which takes minutes: it runs while the user works, and the
  // first diagram waits for the same start.
  if (startup) diagrams().prepare(startup).catch(error => output.error('Cannot start the RaC server. ' + String(error)));
  if (context.extensionMode === vscode.ExtensionMode.Development && ['retry', 'spec'].includes(process.env.RAC_DEMO)) {
    const symbol = process.env.RAC_DEMO === 'spec' ? 'SagaSpecification : Specification' : 'FEAT_PAYMENT_RETRY';
    const uri = Uri.joinPath(workspace.workspaceFolders[0].uri, 'examples/Saga/Saga.Rac/Saga.Specification.cs');
    window.showTextDocument(uri).then(editor => {
      const pos = editor.document.positionAt(editor.document.getText().indexOf(symbol));
      editor.selection = new vscode.Selection(pos, pos);
      editor.revealRange(editor.selection);
      return vscode.commands.executeCommand('rac.diagram');
    });
  }
}
module.exports = {activate};
