// The workspace behind every diagram: the live graph that rac lsp reads from the sources, the evidence of the last trace,
// and the edits that a diagram operation asks the server for. Without the server, the diagram shows the last trace
// and cannot be edited.
import * as vscode from 'vscode';
import { spawn, ChildProcess } from 'node:child_process';
import { LiveGraph, Operation, Rule } from './live';
import { LayoutFile } from './layout';

// eslint-disable-next-line @typescript-eslint/no-require-imports
const graph = require('../trace');

export interface Edge { from: string; relation: string; to: string }
export interface Concept {
  id: string; kind: string; name: string; result?: unknown;
  // For a test whose evidence was produced on other code: the first concept that changed since.
  outdated?: string;
}
interface Site { id: string; file: string; line: number; column: number; length: number; declaration?: boolean }
export interface Trace {
  schema: number; framework: string; started: string; sources: Record<string, string>;
  nodes: Concept[]; edges: Edge[]; sites: Site[];
  // The digests that each test's evidence was produced on, by test and concept.
  basis?: Record<string, Record<string, string>>;
}
export interface Outcome { refusal?: string; inverse?: Operation; id?: string }

// The relations that a diagram can declare, as the server gives them. Without a server, none.
export const rules = new Map<string, Rule>();

const identifier = /^[A-Za-z_][A-Za-z0-9_]*$/;

export class Workspace {
  trace?: Trace;
  live?: LiveGraph;
  readonly layout: LayoutFile;
  stale = false;
  running = false;
  readonly output = vscode.window.createOutputChannel('RaC');
  private readonly changed = new vscode.EventEmitter<void>();
  readonly onChange = this.changed.event;
  private process?: ChildProcess;
  private again = false;
  private timer?: NodeJS.Timeout;
  private merged?: { key: unknown[]; value: Trace };
  private readonly subscriptions: vscode.Disposable[] = [];

  constructor(readonly folder: vscode.WorkspaceFolder) {
    this.layout = new LayoutFile(folder);
    this.subscriptions.push(this.layout, this.layout.onChange(() => this.changed.fire()));
  }

  // Starts rac lsp for the framework of the last trace, in a trusted workspace only: it loads the build's analyzers.
  async start(): Promise<void> {
    await this.layout.load();
    if (this.live || !vscode.workspace.isTrusted) return;
    const frameworks = vscode.workspace.getConfiguration('rac', this.folder.uri).get<string[]>('frameworks', ['net10.0', 'net11.0']);
    const framework = this.trace?.framework ?? frameworks[0] ?? 'net10.0';
    const live = this.live = new LiveGraph(this.folder, framework, this.output);
    this.subscriptions.push(live.onChange(current => {
      rules.clear();
      for (const rule of current.rules) rules.set(rule.relation, rule);
      this.changed.fire();
    }));
    // A first start in the container builds for minutes: the diagram shows the trace meanwhile.
    void live.start();
  }

  get serving(): boolean { return !!this.live?.ready; }

  // Read the newest trace, for its evidence. Without a server, it is the whole diagram.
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
    // The trace of the framework that the server reads comes first. While the checks run, the trace on screen stays.
    const framework = this.live?.framework ?? (this.running ? this.trace?.framework : undefined);
    const latest = (framework && traces.find(trace => trace.framework === framework)) || traces[0];
    if (!latest) return;
    this.trace = latest;
    const files = new Map<string, Buffer>();
    await Promise.all(Object.keys(latest.sources).map(async file => {
      try {
        files.set(file, Buffer.from(await vscode.workspace.fs.readFile(vscode.Uri.joinPath(this.folder.uri, file))));
      } catch { /* A missing source makes the trace stale. */ }
    }));
    this.stale = !graph.current(latest, files);
    this.changed.fire();
  }

  // The graph on screen: the server's structure with the evidence of the trace for the tests it still has, or the
  // trace alone without a server.
  effective(): Trace | undefined {
    const live = this.live?.ready ? this.live.graph : undefined;
    const trace = this.trace;
    if (!live) return trace;
    const key = [live, trace];
    if (this.merged && this.merged.key.every((part, index) => part === key[index])) return this.merged.value;
    const ids = new Set(live.nodes.map(node => node.id));
    const results = (trace?.edges ?? []).filter(edge => edge.relation === 'resultOf' && ids.has(edge.to));
    const kept = new Set(results.map(edge => edge.from));
    const value: Trace = {
      schema: 2, framework: live.framework, started: trace?.started ?? '', sources: trace?.sources ?? {},
      nodes: [...live.nodes.map(node => node.kind === 'test' ? { ...node, outdated: this.outdated(node.id) } : node),
        ...(trace?.nodes ?? []).filter(node => kept.has(node.id))],
      edges: [...live.edges, ...results],
      sites: live.sites
    };
    this.merged = { key, value };
    return value;
  }

  // The first concept on which a test's evidence rests that has changed since the run, from the digests.
  private outdated(test: string): string | undefined {
    const basis = this.trace?.basis?.[test], digests = this.live?.graph?.digests;
    if (!basis || !digests) return;
    return Object.entries(basis).find(([id, digest]) => digests[id] !== digest)?.[0];
  }

  // The number of tests whose results were produced on other code.
  get outdatedTests(): number {
    return this.effective()?.nodes.filter(node => node.outdated).length ?? 0;
  }

  concept(id: string): Concept | undefined {
    return this.effective()?.nodes.find(node => node.id === id);
  }

  allows(edge: Edge): string | undefined {
    if (!this.serving) return 'The RaC server is not running, so the diagram cannot change the sources.';
    const rule = rules.get(edge.relation);
    const from = this.concept(edge.from), to = this.concept(edge.to);
    if (!rule) return 'The relation ' + edge.relation + ' is derived from the code and cannot be edited here.';
    if (!from || !to) return 'This relation joins a concept that is no longer in the sources.';
    if (!rule.from.includes(from.kind) || !rule.to.includes(to.kind))
      return 'A ' + from.kind + ' cannot declare ' + edge.relation + ' towards a ' + to.kind + '.';
  }

  // Asks the server for an edit and applies it to the editors, without saving: it is undone like any refactoring.
  // An undo is sent without a version, as the server checks the text that the edit left.
  async apply(operation: Operation, options: { undo?: boolean } = {}): Promise<Outcome> {
    if (!this.live) return { refusal: 'The RaC server is not running, so the diagram cannot change the sources.' };
    const result = await this.live.edit(operation, !options.undo);
    if (result.refusal || !result.workspaceEdit) return { refusal: result.refusal ?? 'The server returned no edit.' };
    const changes = (result.ids ?? []).filter(change => change.from !== change.to);
    if (changes.length && !options.undo) {
      const listed = changes.slice(0, 5).map(change => change.from + ' → ' + change.to).join(', ') + (changes.length > 5 ? ', …' : '');
      const choice = await vscode.window.showWarningMessage('This rename changes the stable ID: ' + listed + '.', {
        modal: true, detail: 'Evidence recorded under the old ID no longer attaches until the next run. ' +
          'A released specification needs an ID migration (PLAN-CSharp §3).' }, 'Rename');
      if (choice !== 'Rename') return {};
    }
    if (!await vscode.workspace.applyEdit(result.workspaceEdit)) return { refusal: 'The editor refused the edit.' };
    this.layout.rename(changes);
    return { inverse: result.inverse, id: result.id };
  }

  relate(edge: Edge, present: boolean): Promise<Outcome> {
    const refusal = this.allows(edge);
    if (refusal) return Promise.resolve({ refusal });
    return this.apply({ operation: present ? 'addRelation' : 'removeRelation', ...edge });
  }

  move(before: Edge, after: Edge): Promise<Outcome> {
    const refusal = this.allows(after);
    if (refusal) return Promise.resolve({ refusal });
    return this.apply({ operation: 'moveRelation', before, after });
  }

  // Renames the symbol behind a concept and every reference to it, with Roslyn, in both server modes.
  rename(id: string, name: string): Promise<Outcome> {
    if (!identifier.test(name)) return Promise.resolve({ refusal: 'A name must be a C# identifier.' });
    return this.apply({ operation: 'rename', id, name });
  }

  // Adds a requirement or a feature after its siblings. Its box keeps the place where it was dropped.
  async create(spec: string, kind: string, focus: string, position?: { x: number; y: number }): Promise<Outcome> {
    const trace = this.effective();
    if (!trace || !this.serving) return { refusal: 'The RaC server is not running, so the diagram cannot change the sources.' };
    const siblings = trace.nodes.filter(node => node.kind === kind && node.id.startsWith(spec + ':'));
    const numbers = siblings.map(node => Number(/^REQ_(\d+)/.exec(node.name)?.[1])).filter(Number.isFinite);
    const suggestion = kind === 'requirement'
      ? 'REQ_' + String(Math.max(0, ...numbers) + 1).padStart(3, '0') + '_Describe_The_Need' : 'FEAT_NEW_FEATURE';
    const name = await vscode.window.showInputBox({
      title: 'New ' + kind, value: suggestion, prompt: 'Class name of the ' + kind,
      validateInput: value => !identifier.test(value) ? 'Use a C# identifier.'
        : trace.nodes.some(node => node.name === value) ? 'This name is already used.' : undefined
    });
    if (!name) return {};
    const text = await vscode.window.showInputBox({
      title: 'New ' + kind, prompt: kind === 'requirement' ? 'Statement of the requirement' : 'Title of the feature',
      value: kind === 'requirement' ? 'The system shall ' : ''
    });
    if (text === undefined) return {};
    const outcome = await this.apply({ operation: 'newConcept', spec, kind, name, text });
    if (outcome.id && position) this.layout.set(focus, { [outcome.id]: position });
    return outcome;
  }

  // Open the declaration of a concept. Without focus, the diagram keeps the keyboard.
  async reveal(id: string, column: vscode.ViewColumn | undefined, preserveFocus: boolean): Promise<void> {
    const node = this.concept(id);
    const site = this.effective()?.sites.find(item => item.id === id && item.declaration);
    if (!node || !site || !/^(examples|src|tests)\/[\w./-]+\.cs$/.test(site.file) || site.file.includes('..')) return;
    const document = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(this.folder.uri, site.file));
    let start = new vscode.Position(site.line, site.column);
    // A site of an older trace is found again by name.
    if (document.getText(new vscode.Range(start, start.translate(0, node.name.length))) !== node.name) {
      const text = document.getText();
      const offset = text.search(new RegExp('\\b(?:class|record|struct|interface|enum)\\s+' + node.name + '\\b'));
      start = document.positionAt(offset < 0 ? Math.max(0, text.indexOf(node.name)) : text.indexOf(node.name, offset));
    }
    const selection = new vscode.Range(start, start.translate(0, node.name.length));
    const visible = vscode.window.visibleTextEditors.find(editor => editor.document === document);
    // Following a selection only moves an editor that is already on screen. It never opens a tab by itself.
    if (preserveFocus && !visible) return;
    await vscode.window.showTextDocument(document, { selection, preserveFocus, preview: true, viewColumn: visible?.viewColumn ?? column });
  }

  // The concept under a position. The server's sites follow unsaved text; a trace's sites only a saved, current file.
  at(document: vscode.TextDocument, position: vscode.Position): string | undefined {
    const current = this.serving ? this.effective() : !this.stale ? this.trace : undefined;
    if (!current) return;
    const file = vscode.workspace.asRelativePath(document.uri, false).replaceAll('\\', '/');
    return graph.at(current, file, position.line, position.character);
  }

  // Run the checks that write the trace, once per framework and one after the other, because every run builds the
  // same projects. The framework on screen runs last, so that its trace is the newest when the run ends.
  // A run that is overtaken by a new request is followed by another.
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
        if (failed.length) vscode.window.showWarningMessage('The RaC checks failed for ' + failed.join(', ') + '.',
          'Show output').then(choice => choice && this.output.show());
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
    this.live?.dispose();
    for (const subscription of this.subscriptions) subscription.dispose();
    this.output.dispose();
    this.changed.dispose();
  }
}
