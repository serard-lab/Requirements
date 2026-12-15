// The traced workspace behind every diagram: the last trace, the edits not yet confirmed by a check run,
// and the C# source edits that a diagram operation turns into.
import * as vscode from 'vscode';
import { spawn, ChildProcess } from 'node:child_process';

// eslint-disable-next-line @typescript-eslint/no-require-imports
const graph = require('../trace');
// eslint-disable-next-line @typescript-eslint/no-require-imports
const source = require('../source-edit');

export interface Edge { from: string; relation: string; to: string }
export interface Concept { id: string; kind: string; name: string; file?: string; position?: { x: number; y: number } }
interface Site { id: string; file: string; line: number; column: number; length: number; declaration?: boolean }
export interface Trace {
  schema: number; framework: string; started: string; sources: Record<string, string>;
  nodes: Concept[]; edges: Edge[]; sites: Site[];
}

const same = (a: Edge, b: Edge) => a.from === b.from && a.relation === b.relation && a.to === b.to;

export class Workspace {
  trace?: Trace;
  stale = false;
  running = false;
  // Diagram edits that are written to the source but not yet part of a trace.
  added: Edge[] = [];
  removed: Edge[] = [];
  created: Concept[] = [];
  renamed = new Map<string, string>();
  readonly output = vscode.window.createOutputChannel('RaC');
  private readonly changed = new vscode.EventEmitter<void>();
  readonly onChange = this.changed.event;
  // The exact inverse of each relation edit, so that undo gives back the same text and not only the same meaning.
  private readonly inverse = new Map<string, { after: string; edit: { start: number; end: number; text: string } }>();
  private process?: ChildProcess;
  private again = false;
  private timer?: NodeJS.Timeout;

  constructor(readonly folder: vscode.WorkspaceFolder) {}

  get pending(): boolean {
    return this.added.length + this.removed.length + this.created.length + this.renamed.size > 0;
  }

  // Read the newest trace. A trace that matches the saved sources replaces every pending edit.
  async load(): Promise<void> {
    const uris = await vscode.workspace.findFiles(new vscode.RelativePattern(this.folder, '.rac/trace.net*.json'), null);
    const traces: Trace[] = [];
    for (const uri of uris) {
      try {
        const trace = JSON.parse(Buffer.from(await vscode.workspace.fs.readFile(uri)).toString('utf8'));
        if (trace.schema === 2) traces.push(trace);
      } catch { /* A trace that is being written is read again on its next change. */ }
    }
    traces.sort((a, b) => b.started.localeCompare(a.started));
    // While the checks run, the trace of another framework does not replace the one on screen.
    const latest = (this.running && traces.find(trace => trace.framework === this.trace?.framework)) || traces[0];
    if (!latest) return;
    this.trace = latest;
    const files = new Map<string, Buffer>();
    await Promise.all(Object.keys(latest.sources).map(async file => {
      try {
        files.set(file, Buffer.from(await vscode.workspace.fs.readFile(vscode.Uri.joinPath(this.folder.uri, file))));
      } catch { /* A missing source makes the trace stale. */ }
    }));
    this.stale = !graph.current(latest, files);
    if (!this.stale) {
      this.added = [];
      this.removed = [];
      this.created = [];
      this.renamed.clear();
    }
    this.changed.fire();
  }

  // The trace as the sources now describe it: confirmed facts plus the pending diagram edits.
  effective(): Trace | undefined {
    const trace = this.trace;
    if (!trace) return;
    return {
      ...trace,
      nodes: [...trace.nodes.map(node => this.renamed.has(node.id) ? { ...node, name: this.renamed.get(node.id)! } : node),
        ...this.created],
      edges: [...trace.edges.filter(edge => !this.removed.some(gone => same(gone, edge))), ...this.added],
      sites: [...trace.sites, ...this.created.map(node =>
        ({ id: node.id, file: node.file!, line: 0, column: 0, length: 0, declaration: true }))]
    };
  }

  concept(id: string): Concept | undefined {
    return this.effective()?.nodes.find(node => node.id === id);
  }

  isPending(edge: Edge): boolean {
    return this.added.some(item => same(item, edge));
  }

  // Find the document and the declared name behind a concept. A criterion's relations live on the class
  // tagged with its identifier, which can sit in another file than the identifier itself.
  private async locate(id: string): Promise<{ document: vscode.TextDocument; name: string } | undefined> {
    const node = this.concept(id);
    if (!node) return;
    const sites = this.effective()!.sites.filter(site => site.id === id);
    const files = [...new Set(sites.sort((a, b) => Number(!!b.declaration) - Number(!!a.declaration)).map(site => site.file))];
    let fallback: vscode.TextDocument | undefined;
    for (const file of files) {
      if (!/^(examples|src|tests)\/[\w./-]+\.cs$/.test(file) || file.includes('..')) continue;
      const document = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(this.folder.uri, file));
      const owner = source.owner(document.getText(), node.name);
      if (owner && owner.name !== node.name) return { document, name: node.name };
      if (owner && node.kind !== 'criterion') fallback ??= document;
    }
    return fallback && { document: fallback, name: node.name };
  }

  private async replace(document: vscode.TextDocument, edit: { start: number; end: number; text: string }): Promise<boolean> {
    const change = new vscode.WorkspaceEdit();
    change.replace(document.uri, new vscode.Range(document.positionAt(edit.start), document.positionAt(edit.end)), edit.text);
    return await vscode.workspace.applyEdit(change) && await document.save();
  }

  allows(edge: Edge): string | undefined {
    const rule = source.relations[edge.relation];
    const from = this.concept(edge.from), to = this.concept(edge.to);
    if (!rule) return 'The relation ' + edge.relation + ' is derived from the code and cannot be edited here.';
    if (!from || !to) return 'This relation joins a concept that is no longer in the trace.';
    if (!rule.from.includes(from.kind) || !rule.to.includes(to.kind))
      return 'A ' + from.kind + ' cannot declare ' + edge.relation + ' towards a ' + to.kind + '.';
  }

  // Declare or withdraw a relation in the C# source. Returns a message when the source does not allow it.
  async relate(edge: Edge, present: boolean): Promise<string | undefined> {
    const refusal = this.allows(edge);
    if (refusal) return refusal;
    const known = this.effective()!.edges.some(item => same(item, edge));
    if (known === present) return present ? 'This relation is already declared.' : 'This relation is not declared.';
    const found = await this.locate(edge.from);
    const target = this.concept(edge.to)!.name;
    if (!found) return 'No class declares ' + this.concept(edge.from)!.name + ' in the traced sources.';
    const key = JSON.stringify([edge, present]), before = found.document.getText();
    const memo = this.inverse.get(key);
    this.inverse.delete(key);
    const edit = memo?.after === before ? memo.edit : (present ? source.add : source.remove)(before, found.name, edge.relation, target);
    if (!edit) return present ? 'The relation could not be added to ' + found.name + '.'
      : 'This relation is not declared with ' + source.relations[edge.relation].marker + '<' + target + '>, so edit it in the source.';
    if (!await this.replace(found.document, edit)) return 'The source edit was rejected.';
    this.inverse.set(JSON.stringify([edge, !present]), { after: found.document.getText(),
      edit: { start: edit.start, end: edit.start + edit.text.length, text: before.slice(edit.start, edit.end) } });
    const [same_, other] = present ? [this.removed, this.added] : [this.added, this.removed];
    const index = same_.findIndex(item => same(item, edge));
    if (index >= 0) same_.splice(index, 1);
    else other.push(edge);
    this.touched();
  }

  // Rename the declaration with the C# language service, so that every reference follows.
  async rename(id: string, name: string): Promise<string | undefined> {
    const node = this.concept(id);
    const site = this.effective()?.sites.find(item => item.id === id && item.declaration);
    if (!node || !site) return 'This concept has no declaration in the traced sources.';
    if (!source.identifier.test(name)) return 'A name must be a C# identifier.';
    if (name === node.name) return;
    const document = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(this.folder.uri, site.file));
    const text = document.getText();
    const declared = new RegExp('\\b(?:class|record|struct|interface)\\s+(' + node.name + ')\\b').exec(text);
    const offset = declared ? declared.index + declared[0].length - node.name.length
      : text.search(new RegExp('\\b' + node.name + '\\b'));
    if (offset < 0) return 'The declaration of ' + node.name + ' was not found.';
    let edit: vscode.WorkspaceEdit | undefined;
    try {
      edit = await vscode.commands.executeCommand<vscode.WorkspaceEdit>(
        'vscode.executeDocumentRenameProvider', document.uri, document.positionAt(offset), name);
    } catch (error) {
      return 'The C# language service refused the rename: ' + (error as Error).message;
    }
    if (!edit?.size) return 'The C# language service returned no rename. Wait until it has loaded the project.';
    if (!await vscode.workspace.applyEdit(edit)) return 'The rename was rejected.';
    for (const [uri] of edit.entries()) await (await vscode.workspace.openTextDocument(uri)).save();
    this.renamed.set(id, name);
    this.touched();
  }

  // Append a new requirement or feature to the file that holds its siblings.
  async create(spec: string, kind: string, position?: { x: number; y: number }): Promise<string | undefined> {
    const trace = this.effective();
    if (!trace) return;
    const siblings = trace.nodes.filter(node => node.kind === kind && node.id.startsWith(spec + ':'));
    const file = trace.sites.find(site => site.declaration && siblings.some(node => node.id === site.id))?.file;
    if (!file) return void vscode.window.showWarningMessage('This specification has no ' + kind + ' yet. Declare the first one in the source.');
    const numbers = siblings.map(node => Number(/^REQ_(\d+)/.exec(node.name)?.[1])).filter(Number.isFinite);
    const suggestion = kind === 'requirement'
      ? 'REQ_' + String(Math.max(0, ...numbers) + 1).padStart(3, '0') + '_Describe_The_Need' : 'FEAT_NEW_FEATURE';
    const name = await vscode.window.showInputBox({
      title: 'New ' + kind, value: suggestion, prompt: 'Class name of the ' + kind,
      validateInput: value => !source.identifier.test(value) ? 'Use a C# identifier.'
        : trace.nodes.some(node => node.name === value) ? 'This name is already used.' : undefined
    });
    if (!name) return;
    const statement = await vscode.window.showInputBox({
      title: 'New ' + kind, prompt: kind === 'requirement' ? 'Statement of the requirement' : 'Title of the feature',
      value: kind === 'requirement' ? 'The system shall ' : ''
    });
    if (statement === undefined) return;
    const document = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(this.folder.uri, file));
    const edit = source.concept(document.getText(), kind, name, statement);
    if (!edit || !await this.replace(document, edit))
      return void vscode.window.showWarningMessage('The ' + kind + ' could not be added to ' + file + '.');
    const id = spec + ':NEW:' + name;
    this.created.push({ id, kind, name, file, position });
    this.added.push({ from: spec, relation: 'contains', to: id });
    this.touched();
    return id;
  }

  // Open the declaration of a concept. Without focus, the diagram keeps the keyboard.
  async reveal(id: string, column: vscode.ViewColumn | undefined, preserveFocus: boolean): Promise<void> {
    const node = this.concept(id);
    const site = this.effective()?.sites.find(item => item.id === id && item.declaration);
    if (!node || !site || !/^(examples|src|tests)\/[\w./-]+\.cs$/.test(site.file) || site.file.includes('..')) return;
    const document = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(this.folder.uri, site.file));
    const text = document.getText();
    let start = new vscode.Position(site.line, site.column);
    // A stale or pending site is found again by name.
    if (document.getText(new vscode.Range(start, start.translate(0, node.name.length))) !== node.name) {
      const offset = text.search(new RegExp('\\b(?:class|record)\\s+' + node.name + '\\b'));
      start = document.positionAt(offset < 0 ? Math.max(0, text.indexOf(node.name)) : text.indexOf(node.name, offset));
    }
    const selection = new vscode.Range(start, start.translate(0, node.name.length));
    const visible = vscode.window.visibleTextEditors.find(editor => editor.document === document);
    // Following a selection only moves an editor that is already on screen. It never opens a tab by itself.
    if (preserveFocus && !visible) return;
    await vscode.window.showTextDocument(document, { selection, preserveFocus, preview: true, viewColumn: visible?.viewColumn ?? column });
  }

  at(document: vscode.TextDocument, position: vscode.Position): string | undefined {
    if (!this.trace || this.stale) return;
    const file = vscode.workspace.asRelativePath(document.uri, false).replaceAll('\\', '/');
    return graph.at(this.trace, file, position.line, position.character);
  }

  private touched(): void {
    this.stale = true;
    this.changed.fire();
    if (vscode.workspace.getConfiguration('rac', this.folder.uri).get<string>('checks', 'afterDiagramEdit') === 'afterDiagramEdit')
      this.check(2000);
  }

  // Run the checks that write the trace, once per framework and one after the other, because every run builds the
  // same projects. The framework on screen runs last, so that its trace is the newest when the run ends.
  // A run that is overtaken by a new edit is followed by another.
  check(delay = 0): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => {
      if (this.process) return void (this.again = true);
      if (!vscode.workspace.isTrusted) return;
      const settings = vscode.workspace.getConfiguration('rac', this.folder.uri);
      const template = settings.get('checkCommand', 'dotnet run --project tests/RaC.Checks -c Release -f ${framework}');
      const valid = (framework: string) => /^net\d+\.\d+$/.test(framework);
      const current = valid(this.trace?.framework ?? '') ? this.trace!.framework : undefined;
      let frameworks = [...new Set(settings.get<string[]>('frameworks', ['net10.0', 'net11.0']).filter(valid))];
      if (!frameworks.length) frameworks = [current ?? 'net10.0'];
      frameworks.sort((a, b) => Number(a === current) - Number(b === current));
      const commands = template.includes('${framework}')
        ? frameworks.map(framework => template.replaceAll('${framework}', framework)) : [template];
      this.running = true;
      this.changed.fire();
      const failed: string[] = [];
      const finish = () => {
        this.running = false;
        if (failed.length) vscode.window.showWarningMessage('The RaC checks failed for ' + failed.join(', ') +
          '. The diagram keeps its pending edits.', 'Show output').then(choice => choice && this.output.show());
        const again = this.again;
        this.again = false;
        this.load().then(() => again && this.check());
      };
      const step = (index: number) => {
        if (index === commands.length) return finish();
        const command = commands[index];
        this.output.appendLine('> ' + command);
        const child = this.process = spawn(command, { cwd: this.folder.uri.fsPath, shell: true, windowsHide: true });
        child.stdout?.on('data', data => this.output.append(String(data)));
        child.stderr?.on('data', data => this.output.append(String(data)));
        const done = (code: number | null) => {
          if (this.process !== child) return;
          this.process = undefined;
          this.output.appendLine('> exit ' + code);
          if (code) failed.push(commands.length > 1 ? frameworks[index] : 'the check command');
          step(index + 1);
        };
        child.on('error', error => { this.output.appendLine(String(error)); done(-1); });
        child.on('exit', done);
      };
      step(0);
    }, delay);
  }

  dispose(): void {
    clearTimeout(this.timer);
    const child = this.process;
    this.process = undefined;
    child?.kill();
    this.output.dispose();
    this.changed.dispose();
  }
}
