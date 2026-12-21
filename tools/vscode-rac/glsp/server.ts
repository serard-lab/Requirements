// The GLSP server of the RaC diagram. It runs inside the extension host, builds the graphical model from the live
// graph and the trace's evidence, and turns diagram operations into edits that rac lsp computes.
import 'reflect-metadata';
import {
  Action, ActionHandler, ApplyLabelEditOperation, Args, ClientId, Command, CreateEdgeOperation, CreateNodeOperation,
  DefaultModelState, DeleteElementOperation, DiagramConfiguration, DiagramModule, EdgeTypeHint, GEdge, GGraph, GLabel,
  GModelChangeBoundsOperationHandler, GModelChangeRoutingPointsOperationHandler, GModelElement, GModelFactory,
  GModelRoot, GNode, LabelEditValidator, MaybePromise, ModelState, ModelSubmissionHandler, OperationHandler,
  OperationHandlerFactory, OperationHandlerRegistry, SetTypeHintsAction,
  PaletteItem, Point, ReconnectEdgeOperation, RequestModelAction, ServerLayoutKind, ShapeTypeHint, SourceModelStorage,
  ToolPaletteItemProvider, TriggerEdgeCreationAction, TriggerNodeCreationAction, ValidationStatus, getDefaultMapping
} from '@eclipse-glsp/server';
import {
  AbstractLayoutConfigurator, DefaultElementFilter, ElementFilter, ElkFactory, ElkLayoutModule, GlspElkLayoutEngine, LayoutConfigurator
} from '@eclipse-glsp/layout-elk';
import type { LayoutOptions } from 'elkjs';
import { inject, injectable } from 'inversify';
import * as vscode from 'vscode';
import { Edge, Outcome, Workspace, rules } from './workspace';
import type { Operation } from './live';
import type { Positions } from './layout';

// eslint-disable-next-line @typescript-eslint/no-require-imports
const { view, parseView, relationMap, lanes } = require('../diagram');

export const kinds = ['spec', 'requirement', 'feature', 'criterion', 'test', 'evidence', 'operation', 'product',
  'precondition', 'artefact', 'context', 'property', 'risk', 'toggle', 'group', 'kind'];
const derived = ['contains', 'belongsTo', 'boundTo', 'declaredOn', 'usesType', 'calls', 'checks', 'resultOf', 'assumes',
  'exercises', 'reads'];
const plural: Record<string, string> = { criterion: 'Criteria', property: 'Properties' };

// A view of the designs of a system workspace as boxes and edges, as rac design serve gives it.
export interface DesignGraph {
  nodes: { id: string; kind: string; name: string; rows: string[]; parent?: string | null }[];
  edges: { id: string; source: string; target: string; kind: string; label?: string | null }[];
}

// A focus of the form design:<view> draws a view of the designs, such as design:Orders.PaymentRetry.states.
export const designPrefix = 'design:';
export const designOf = (focus: string) => focus.startsWith(designPrefix) ? focus.slice(designPrefix.length) : undefined;

// What the server shares with the extension that hosts it.
export const host: {
  workspace?: Workspace;
  // The graph of a view of the designs, from the design session of the extension.
  design?: (view: string) => DesignGraph | undefined;
  focus: Map<string, string>;
  // Per diagram: whether the next model needs a full layout, because a node has no position yet.
  layout: Map<string, boolean>;
  // Per diagram: the graphical model last built, for tests and selection.
  models: Map<string, GModelRoot>;
  focused(client: string, id: string): void;
  column?: vscode.ViewColumn;
} = { focus: new Map(), layout: new Map(), models: new Map(), focused: () => undefined };

const encode = (prefix: string, value: string) => prefix + Buffer.from(value).toString('base64url');
export const nodeId = (id: string) => encode('n', id);
const edgeId = (edge: Edge) => encode('e', JSON.stringify([edge.from, edge.relation, edge.to]));
export function conceptOf(element: string): string | undefined {
  return element.startsWith('n') ? Buffer.from(element.slice(1).split('_')[0], 'base64url').toString() : undefined;
}
// The key of a box in the layout file: its stable ID, a group as spec#kind, a kind of a relation map as #kind.
function boxKey(element: string): string | undefined {
  if (element.startsWith('k')) return '#' + Buffer.from(element.slice(1), 'base64url').toString();
  const id = conceptOf(element);
  if (!id) return;
  if (element === nodeId(id)) return id;
  const group = /_g([a-z]+)$/.exec(element);
  return group && element === nodeId(id) + '_g' + group[1] ? id + '#' + group[1] : undefined;
}
function positionsOf(nodes: GNode[]): Positions {
  const positions: Positions = {};
  for (const node of nodes) {
    const key = boxKey(node.id);
    if (key && node.position) positions[key] = { x: Math.round(node.position.x), y: Math.round(node.position.y) };
  }
  return positions;
}
function allNodes(element: GModelElement, found: GNode[] = []): GNode[] {
  if (element instanceof GNode) found.push(element);
  element.children.forEach(child => allNodes(child, found));
  return found;
}
function edgeOf(element: string): Edge | undefined {
  if (!element.startsWith('e')) return;
  const [from, relation, to] = JSON.parse(Buffer.from(element.slice(1).split('_')[0], 'base64url').toString());
  return { from, relation, to };
}

@injectable()
export class RacState extends DefaultModelState {
  focus = '';
  // The concept whose neighbourhood the current positions belong to.
  drawn = '';
  layoutRevision = 0;
  // The view a box or an edge of a relation map opens on double-click.
  targets = new Map<string, string>();
}

// A focus is a concept, or a relation map or traceability lanes of a specification.
export function known(trace: { nodes: { id: string }[] } | undefined, focus: string): boolean {
  const design = designOf(focus);
  if (design !== undefined) return !!host.design?.(design);
  const chosen = parseView(focus);
  return !!trace?.nodes.some(node => node.id === (chosen ? chosen.spec : focus));
}

@injectable()
class RacStorage implements SourceModelStorage {
  @inject(ModelState) protected state!: RacState;

  loadSourceModel(_action: RequestModelAction): void {
    this.state.focus = host.focus.get(this.state.clientId) ?? '';
  }

  saveSourceModel(): void { /* Every operation is an edit of the C# editors, which their owner saves. */ }
}

@injectable()
class RacConfiguration implements DiagramConfiguration {
  // The model state depends on this configuration, so the layout flag is read from the shared host.
  @inject(ClientId) protected client!: string;
  needsClientLayout = true;
  animatedUpdate = true;

  get layoutKind(): ServerLayoutKind {
    return host.layout.get(this.client) !== false ? ServerLayoutKind.AUTOMATIC : ServerLayoutKind.MANUAL;
  }

  get typeMapping() { return getDefaultMapping(); }

  get shapeTypeHints(): ShapeTypeHint[] {
    return [...kinds, 'design'].map(kind => ({ elementTypeId: 'node:' + kind, deletable: false, reparentable: false,
      repositionable: true, resizable: false }));
  }

  get edgeTypeHints(): EdgeTypeHint[] {
    const all = kinds.map(kind => 'node:' + kind);
    const types = (list: string[]) => list.map(kind => 'node:' + kind);
    return [
      ...[...rules.values()].map(rule => ({
        elementTypeId: 'edge:' + rule.relation, deletable: true, repositionable: true, routable: true,
        sourceElementTypeIds: types(rule.from), targetElementTypeIds: types(rule.to) })),
      ...derived.map(relation => ({ elementTypeId: 'edge:' + relation, deletable: false, repositionable: false,
        routable: true, sourceElementTypeIds: all, targetElementTypeIds: all })),
      { elementTypeId: 'edge:map', deletable: false, repositionable: false, routable: true,
        sourceElementTypeIds: ['node:kind'], targetElementTypeIds: ['node:kind'] },
      { elementTypeId: 'edge:design', deletable: false, repositionable: false, routable: true,
        sourceElementTypeIds: ['node:design'], targetElementTypeIds: ['node:design'] }
    ];
  }
}

interface Drawn {
  id: string; kind: string; name: string; label: string; title: string; rows: string[]; status?: string; parent?: string;
}

@injectable()
class RacFactory implements GModelFactory {
  @inject(ModelState) protected state!: RacState;

  createModel(): void {
    const state = this.state, workspace = host.workspace, trace = workspace?.effective();
    const old = new Map<string, { position?: Point; size?: { width: number; height: number }; points?: Point[] }>();
    const collect = (element: GModelElement) => {
      if (element instanceof GNode) old.set(element.id, { position: element.position, size: element.size });
      if (element instanceof GEdge) old.set(element.id, { points: element.routingPoints });
      element.children.forEach(collect);
    };
    try {
      if (state.drawn === state.focus && state.layoutRevision === workspace?.layout.revision) collect(state.root);
    } catch { /* No model yet. */ }

    const design = designOf(state.focus);
    if (design !== undefined) return this.drawDesign(design);
    if (trace && !known(trace, state.focus)) {
      // A renamed or removed concept falls back to its specification.
      const spec = (parseView(state.focus)?.spec ?? state.focus).split(':')[0];
      state.focus = trace.nodes.find(node => node.id === spec)?.id ?? trace.nodes.find(node => node.kind === 'spec')?.id ?? '';
      host.focused(state.clientId, state.focus);
    }
    const graph = GGraph.builder().id('rac').addArg('focus', state.focus).build();
    state.targets.clear();
    if (!trace || !workspace) {
      host.layout.set(state.clientId, false);
      return state.updateRoot(graph);
    }
    const nodes = new Map<string, GNode>();
    const groups = new Map<string, GNode>();
    const add = (parent: GModelElement, child: GModelElement) => { parent.children.push(child); child.parent = parent; };
    const text = (id: string, type: string, value: string) => GLabel.builder().id(id).type(type).text(value).build();
    // A box stacks its kind, its name and its rows.
    const box = (id: string, type: string, classes: string[], kind: string, name: string, nameType: string, rows: string[]) => {
      const builder = GNode.builder().id(id).type(type).addCssClasses('rac', ...classes)
        .layout('vbox').addLayoutOption('paddingLeft', 12).addLayoutOption('paddingRight', 12)
        .addLayoutOption('paddingTop', 8).addLayoutOption('paddingBottom', 8).addLayoutOption('vGap', 2)
        .addLayoutOption('hAlign', 'left').add(text(id + '_k', 'label:kind', kind)).add(text(id + '_n', nameType, name));
      rows.forEach((row, index) => builder.add(text(id + '_r' + index, 'label:row', row)));
      return builder.build();
    };
    // A test whose evidence was produced on other code keeps its colour, with a dashed border and the concept that changed.
    const conceptBox = (item: Drawn, extra: string[] = []) => {
      const id = nodeId(item.id);
      const outdated = workspace.concept(item.id)?.outdated;
      const changed = outdated && (workspace.concept(outdated)?.name ?? outdated);
      return box(id, 'node:' + item.kind, [item.kind, ...(item.status ? [item.status] : []), ...extra, ...(outdated ? ['outdated'] : [])],
        item.kind.toUpperCase() + (['requirement', 'criterion'].includes(item.kind) ? ' · ' + item.label : ''),
        item.title, 'label:name', [...item.rows, ...(changed ? ['stale: ' + changed + ' changed'] : [])]);
    };
    const relation = (edge: Edge) => {
      if (!nodes.has(edge.from) || !nodes.has(edge.to)) return;
      const id = edgeId(edge);
      add(graph, GEdge.builder().id(id).type('edge:' + edge.relation).sourceId(nodeId(edge.from)).targetId(nodeId(edge.to))
        .addCssClasses('rac', edge.relation, rules.has(edge.relation) ? 'declared' : 'derived')
        .add(GLabel.builder().id(id + '_l').type('label:edge').text(edge.relation).build()).build());
    };
    const chosen = parseView(state.focus);
    const map = chosen?.mode === 'map' && relationMap(trace, chosen.spec);
    const traced = chosen?.mode === 'lanes' && lanes(trace, state.focus);
    if (map) {
      // One box per kind and one edge per relation, with its number of links and the multiplicity at each end.
      const ids = new Map<string, string>();
      for (const { kind, count, view: target } of map.kinds as { kind: string; count: number; view: string }[]) {
        const id = encode('k', kind);
        ids.set(kind, id);
        state.targets.set(id, target);
        const node = box(id, 'node:kind', ['kind', kind], 'KIND', kind[0].toUpperCase() + kind.slice(1) + ' ×' + count,
          'label:fixed', []);
        nodes.set(kind, node);
        add(graph, node);
      }
      const end = (id: string, value: string, position: number) => GLabel.builder().id(id).type('label:end').text(value)
        .edgePlacement({ position, side: 'top', rotate: false, offset: 4 }).build();
      for (const link of map.links as { from: string; relation: string; to: string; count: number; view: string;
        perSource: string; perTarget: string }[]) {
        const id = encode('m', JSON.stringify([link.from, link.relation, link.to]));
        state.targets.set(id, link.view);
        add(graph, GEdge.builder().id(id).type('edge:map').sourceId(ids.get(link.from)!).targetId(ids.get(link.to)!)
          .addCssClasses('rac', 'map', link.relation, rules.has(link.relation) ? 'declared' : 'derived')
          .add(GLabel.builder().id(id + '_l').type('label:edge').text(link.relation + ' · ' + link.count)
            .edgePlacement({ position: 0.5, side: 'on', rotate: false, offset: 0 }).build())
          .add(end(id + '_s', link.perTarget, 0.12)).add(end(id + '_t', link.perSource, 0.88)).build());
      }
    } else if (traced) {
      // Every concept of the chosen kinds, its link counts as rows, and every chosen link.
      for (const item of traced.nodes as (Drawn & { unlinked: boolean })[]) {
        const node = conceptBox(item, item.unlinked ? ['unlinked'] : []);
        nodes.set(item.id, node);
        add(graph, node);
      }
      for (const edge of traced.edges as Edge[]) relation(edge);
    } else {
      const drawn = view(trace, state.focus);
      if (!drawn) {
        host.layout.set(state.clientId, false);
        return state.updateRoot(graph);
      }
      for (const item of drawn.nodes as Drawn[]) {
        if (item.id === drawn.focus && item.kind === 'spec') {
          const id = nodeId(item.id);
          const head = text(id + '_k', 'label:kind', 'SPEC · ' + item.name + (drawn.summary ? ' · ' + drawn.summary : ''));
          head.position = { x: 12, y: 10 };
          nodes.set(item.id, GNode.builder().id(id).type('node:spec').addCssClasses('rac', 'spec', 'focus').add(head).build());
        } else nodes.set(item.id, conceptBox(item, item.id === drawn.focus ? ['focus'] : []));
      }
      // A specification nests its concepts, one group per kind. A kind with one concept needs no group.
      for (const item of drawn.nodes as Drawn[]) {
        const node = nodes.get(item.id)!;
        if (!item.parent) { add(graph, node); continue; }
        if ((drawn.nodes as Drawn[]).filter(other => other.parent && other.kind === item.kind).length === 1) {
          add(nodes.get(item.parent)!, node);
          continue;
        }
        let group = groups.get(item.kind);
        if (!group) {
          const id = nodeId(item.parent) + '_g' + item.kind;
          const label = text(id + '_k', 'label:kind',
            (plural[item.kind] ?? item.kind[0].toUpperCase() + item.kind.slice(1) + 's').toUpperCase());
          label.position = { x: 10, y: 8 };
          group = GNode.builder().id(id).type('node:group').addCssClasses('rac', 'group').add(label).build();
          groups.set(item.kind, group);
          add(nodes.get(item.parent)!, group);
        }
        add(group, node);
      }
      for (const edge of drawn.edges as Edge[]) relation(edge);
    }
    // Keep the positions the user arranged, on screen or in the layout file. A node without one asks for a full layout.
    const placed = [...nodes.values(), ...groups.values()];
    const saved = workspace.layout.get(state.focus);
    for (const node of placed) {
      const key = boxKey(node.id);
      if (!old.get(node.id)?.position && key && saved[key]) old.set(node.id, { position: saved[key] });
    }
    const layout = placed.some(node => !old.get(node.id)?.position);
    host.layout.set(state.clientId, layout);
    if (!layout) {
      for (const node of placed) {
        node.position = old.get(node.id)!.position!;
        if (!node.layout && old.get(node.id)!.size) node.size = old.get(node.id)!.size!;
      }
      for (const child of graph.children)
        if (child instanceof GEdge && old.get(child.id)?.points) child.routingPoints = old.get(child.id)!.points!;
    }
    if (!layout && state.drawn === state.focus && state.layoutRevision === workspace.layout.revision)
      workspace.layout.set(state.focus, positionsOf(placed));
    state.layoutRevision = workspace.layout.revision;
    state.drawn = state.focus;
    state.updateRoot(graph);
    host.models.set(state.clientId, graph);
  }

  // A view of the designs: its boxes, a plan holding its components, and its edges, laid out by ELK each time. Nothing
  // of it is edited here: the SysML files are the source, and the design commands edit them.
  private drawDesign(name: string): void {
    const state = this.state;
    const graph = GGraph.builder().id('rac').addArg('focus', state.focus).build();
    state.targets.clear();
    const drawn = host.design?.(name);
    host.layout.set(state.clientId, !!drawn);
    if (!drawn) return state.updateRoot(graph);
    const id = (value: string) => encode('d', value);
    const text = (key: string, type: string, value: string) => GLabel.builder().id(key).type(type).text(value).build();
    // A box that holds others, such as a plan, has its kind and name at its top, and ELK places what it holds.
    const holders = new Set(drawn.nodes.map(item => item.parent).filter(Boolean));
    const nodes = new Map<string, GNode>();
    for (const item of drawn.nodes) {
      const key = id(item.id);
      const labels = [text(key + '_k', 'label:kind', item.kind.toUpperCase()), ...(item.name ? [text(key + '_n', 'label:fixed', item.name)] : []),
        ...item.rows.map((row, index) => text(key + '_r' + index, 'label:row', row))];
      const builder = GNode.builder().id(key).type('node:design').addCssClasses('rac', 'design', item.kind);
      if (holders.has(item.id)) labels.forEach((label, index) => { label.position = { x: 12, y: 8 + index * 16 }; });
      else builder.layout('vbox').addLayoutOption('paddingLeft', 12).addLayoutOption('paddingRight', 12)
        .addLayoutOption('paddingTop', 8).addLayoutOption('paddingBottom', 8).addLayoutOption('vGap', 2).addLayoutOption('hAlign', 'left');
      labels.forEach(label => builder.add(label));
      nodes.set(item.id, builder.build());
    }
    for (const item of drawn.nodes) {
      const node = nodes.get(item.id)!, parent = (item.parent && nodes.get(item.parent)) || graph;
      parent.children.push(node);
      node.parent = parent;
    }
    for (const edge of drawn.edges) {
      if (!nodes.has(edge.source) || !nodes.has(edge.target)) continue;
      const key = encode('f', edge.id);
      const builder = GEdge.builder().id(key).type('edge:design').sourceId(id(edge.source)).targetId(id(edge.target))
        .addCssClasses('rac', 'design', edge.kind);
      if (edge.label) builder.add(GLabel.builder().id(key + '_l').type('label:edge').text(edge.label).build());
      graph.children.push(builder.build());
      graph.children[graph.children.length - 1].parent = graph;
    }
    state.drawn = state.focus;
    state.updateRoot(graph);
    host.models.set(state.clientId, graph);
  }
}

// ELK places the boxes that the layout file does not list. Those it lists go back where they were left, and the
// edges that join them are routed again by the client.
class RacLayoutEngine extends GlspElkLayoutEngine {
  override async layout(operation?: Parameters<GlspElkLayoutEngine['layout']>[0]): Promise<GModelRoot> {
    const root = await super.layout(operation);
    const state = this.modelState as RacState, workspace = host.workspace;
    if (!workspace) return root;
    const saved = workspace.layout.get(state.focus);
    const nodes = allNodes(root);
    let moved = false;
    for (const node of nodes) {
      const key = boxKey(node.id);
      if (key && saved[key]) { node.position = saved[key]; moved = true; }
    }
    if (moved) for (const child of root.children) if (child instanceof GEdge) child.routingPoints = [];
    return root;
  }
}

export class RacElkLayoutModule extends ElkLayoutModule {
  protected override bindGlspElkLayoutEngine() {
    return { dynamicValue: (context: { container: { get<T>(id: unknown): T } }) => new RacLayoutEngine(context.container.get(ElkFactory),
      context.container.get(ElementFilter), context.container.get(LayoutConfigurator), context.container.get(ModelState)) } as never;
  }
}

@injectable()
export class RacLayoutConfigurator extends AbstractLayoutConfigurator {
  protected override graphOptions(): LayoutOptions {
    return {
      'elk.algorithm': 'layered', 'elk.direction': 'RIGHT', 'elk.edgeRouting': 'ORTHOGONAL',
      'elk.layered.spacing.nodeNodeBetweenLayers': '56', 'elk.spacing.nodeNode': '16', 'elk.spacing.edgeNode': '14',
      'elk.spacing.edgeEdge': '10', 'elk.layered.spacing.edgeNodeBetweenLayers': '18',
      'elk.layered.spacing.edgeEdgeBetweenLayers': '10', 'elk.edgeLabels.inline': 'true',
      'elk.spacing.edgeLabel': '3', 'elk.layered.nodePlacement.strategy': 'NETWORK_SIMPLEX',
      'elk.layered.considerModelOrder.strategy': 'NODES_AND_EDGES', 'elk.padding': '[top=20,left=20,bottom=20,right=20]'
    };
  }

  protected override nodeOptions(node: GNode): LayoutOptions | undefined {
    if (node.type === 'node:spec' && node.children.some(child => child instanceof GNode))
      return { 'elk.algorithm': 'rectpacking', 'elk.aspectRatio': '1.5', 'elk.spacing.nodeNode': '14',
        'elk.padding': '[top=38,left=14,bottom=14,right=14]' };
    if (node.type === 'node:design' && node.children.some(child => child instanceof GNode))
      return { 'elk.algorithm': 'layered', 'elk.direction': 'DOWN', 'elk.spacing.nodeNode': '14',
        'elk.padding': '[top=46,left=14,bottom=14,right=14]' };
    if (node.type === 'node:group')
      return { 'elk.algorithm': 'rectpacking', 'elk.aspectRatio': '1.8', 'elk.spacing.nodeNode': '10',
        'elk.padding': '[top=30,left=10,bottom=10,right=10]', 'elk.nodeSize.constraints': 'MINIMUM_SIZE',
        'elk.nodeSize.minimum': '(110,40)' };
    return undefined;
  }
}

// Only edge labels are placed by the layout. The labels of a box are arranged by the client.
@injectable()
export class RacElementFilter extends DefaultElementFilter {
  protected override filterLabel(label: GLabel): boolean {
    return label.parent instanceof GEdge;
  }
}

const warn = (message: string | undefined) => { if (message) host.workspace?.warn(message); };

// Edits of the sources as one diagram command. Undo sends the inverses that the server returned, last first, and redo
// the inverses of those. The editors' own undo works too: the edits are not saved.
function sourceCommand(workspace: Workspace, run: () => Promise<Outcome[]>): Command {
  let back: Operation[] = [], forward: Operation[] = [];
  const replay = async (operations: Operation[]) => {
    const next: Operation[] = [];
    for (const operation of [...operations].reverse()) {
      const outcome = await workspace.apply(operation, { undo: true });
      warn(outcome.refusal);
      if (outcome.inverse) next.push(outcome.inverse);
    }
    return next;
  };
  return {
    execute: async () => {
      const outcomes = await run();
      outcomes.forEach(outcome => warn(outcome.refusal));
      back = outcomes.flatMap(outcome => outcome.inverse ? [outcome.inverse] : []);
    },
    undo: async () => { forward = await replay(back); },
    redo: async () => { back = await replay(forward); }
  };
}

@injectable()
class CreateRelationHandler extends OperationHandler {
  readonly operationType = CreateEdgeOperation.KIND;
  readonly label = 'Relation';
  get elementTypeIds(): string[] { return [...rules.keys()].map(relation => 'edge:' + relation); }

  getTriggerActions(): TriggerEdgeCreationAction[] {
    return this.elementTypeIds.map(type => TriggerEdgeCreationAction.create(type));
  }

  createCommand(operation: CreateEdgeOperation): Command | undefined {
    const from = conceptOf(operation.sourceElementId), to = conceptOf(operation.targetElementId);
    if (!from || !to || !host.workspace) return;
    const edge = { from, relation: operation.elementTypeId.slice(5), to };
    const workspace = host.workspace;
    return sourceCommand(workspace, async () => [await workspace.relate(edge, true)]);
  }
}

@injectable()
class CreateConceptHandler extends OperationHandler {
  readonly operationType = CreateNodeOperation.KIND;
  readonly label = 'Concept';
  readonly elementTypeIds = ['node:requirement', 'node:feature'];
  @inject(ModelState) protected state!: RacState;

  getTriggerActions(): TriggerNodeCreationAction[] {
    return this.elementTypeIds.map(type => TriggerNodeCreationAction.create(type));
  }

  createCommand(operation: CreateNodeOperation): Command | undefined {
    const workspace = host.workspace;
    if (!workspace) return;
    const focus = this.state.focus, spec = focus.split(':')[0];
    // Undo takes back the exact text it inserted, as long as nobody changed it since.
    return sourceCommand(workspace, async () => [await workspace.create(spec, operation.elementTypeId.slice(5), focus, operation.location)]);
  }
}

@injectable()
class DeleteRelationHandler extends OperationHandler {
  readonly operationType = DeleteElementOperation.KIND;

  createCommand(operation: DeleteElementOperation): Command | undefined {
    const workspace = host.workspace;
    const edges = operation.elementIds.map(edgeOf).filter((edge): edge is Edge => !!edge);
    if (!workspace) return;
    if (!edges.length) return void warn('Only declared relations can be deleted here. Remove a concept in its source file.');
    return sourceCommand(workspace, async () => {
      const outcomes: Outcome[] = [];
      for (const edge of edges) outcomes.push(await workspace.relate(edge, false));
      return outcomes;
    });
  }
}

@injectable()
class ReconnectRelationHandler extends OperationHandler {
  readonly operationType = ReconnectEdgeOperation.KIND;

  createCommand(operation: ReconnectEdgeOperation): Command | undefined {
    const workspace = host.workspace, before = edgeOf(operation.edgeElementId);
    const from = conceptOf(operation.sourceElementId), to = conceptOf(operation.targetElementId);
    if (!workspace || !before || !from || !to) return;
    const after = { from, relation: before.relation, to };
    if (after.from === before.from && after.to === before.to) return;
    const refusal = workspace.allows(after);
    if (refusal) return void warn(refusal);
    return sourceCommand(workspace, async () => [await workspace.move(before, after)]);
  }
}

@injectable()
class RenameHandler extends OperationHandler {
  readonly operationType = ApplyLabelEditOperation.KIND;
  @inject(ModelState) protected state!: RacState;

  createCommand(operation: ApplyLabelEditOperation): Command | undefined {
    const workspace = host.workspace, id = conceptOf(operation.labelId);
    const before = id && workspace?.concept(id)?.name;
    if (!workspace || !id || !before || before === operation.text) return;
    return sourceCommand(workspace, async () => {
      const outcome = await workspace.rename(id, operation.text);
      // A rename that changes the ID of the concept on screen keeps it on screen.
      if (outcome.id && outcome.id !== id && this.state.focus === id) {
        this.state.focus = outcome.id;
        host.focused(this.state.clientId, outcome.id);
      }
      return [outcome];
    });
  }
}

@injectable()
class RenameValidator extends LabelEditValidator {
  validate(label: string, element: GModelElement): ValidationStatus {
    const id = conceptOf(element.id), node = id && host.workspace?.concept(id);
    const error = (message: string) => ({ severity: ValidationStatus.Severity.ERROR, message });
    if (!node || node.kind === 'evidence') return error('This box has no declaration to rename.');
    if (!/^[A-Za-z_][A-Za-z0-9_]*$/.test(label)) return error('A name must be a C# identifier.');
    return { severity: ValidationStatus.Severity.OK };
  }
}

@injectable()
class RacPalette extends ToolPaletteItemProvider {
  getItems(_args?: Args): PaletteItem[] {
    const item = (id: string, label: string, action: Action, icon: string): PaletteItem =>
      ({ id, label, sortString: label, actions: [action as PaletteItem.TriggerElementCreationAction], icon });
    return [
      { id: 'relations', label: 'Declare a relation', sortString: 'A', actions: [], icon: 'symbol-property',
        children: [...rules.keys()].map(relation =>
          item('edge:' + relation, relation, TriggerEdgeCreationAction.create('edge:' + relation), 'arrow-right')) },
      { id: 'concepts', label: 'Add a concept', sortString: 'B', actions: [], icon: 'symbol-class',
        children: [
          item('node:requirement', 'requirement', TriggerNodeCreationAction.create('node:requirement'), 'checklist'),
          item('node:feature', 'feature', TriggerNodeCreationAction.create('node:feature'), 'package')] }
    ];
  }
}

// Actions of the diagram itself: select another concept, open a declaration, or redraw after a new trace.
@injectable()
class RacActionHandler implements ActionHandler {
  readonly actionKinds = ['racFocus', 'racOpen', 'racRefresh'];
  @inject(ModelState) protected state!: RacState;
  @inject(ModelSubmissionHandler) protected submission!: ModelSubmissionHandler;
  @inject(OperationHandlerRegistry) protected registry!: OperationHandlerRegistry;
  @inject(OperationHandlerFactory) protected factory!: OperationHandlerFactory;
  @inject(DiagramConfiguration) protected configuration!: DiagramConfiguration;
  private hasRules = rules.size > 0;

  execute(action: Action & { elementId?: string; view?: string; preview?: boolean }): MaybePromise<Action[]> {
    const id = action.elementId && conceptOf(action.elementId);
    if (action.kind === 'racOpen') {
      if (id && (!action.preview || vscode.workspace.getConfiguration('rac').get('followSelection', true)))
        return host.workspace?.reveal(id, host.column, action.preview ? 'preview' : 'open').then(() => []) ?? [];
      return [];
    }
    if (action.kind === 'racFocus') {
      // A box or an edge of a relation map names the lanes it opens. A command names a view directly.
      const target = action.view ?? (action.elementId && this.state.targets.get(action.elementId)) ?? id;
      if (!target || target === this.state.focus || !known(host.workspace?.effective(), target)) return [];
      this.state.focus = target;
      host.focused(this.state.clientId, target);
    }
    // A trace can open before the first graph. GLSP registers create operations only at session startup.
    if (!this.hasRules && rules.size) {
      this.registry.registerHandler(this.factory(CreateRelationHandler));
      this.hasRules = true;
      const hints = SetTypeHintsAction.create({
        shapeHints: this.configuration.shapeTypeHints, edgeHints: this.configuration.edgeTypeHints
      });
      return Promise.resolve(this.submission.submitModel()).then(actions => [hints, ...actions]);
    }
    return this.submission.submitModel();
  }
}

@injectable()
export class RacDiagramModule extends DiagramModule {
  readonly diagramType = 'rac';

  protected bindSourceModelStorage() { return RacStorage; }
  protected bindModelState() { return { service: RacState }; }
  protected bindDiagramConfiguration() { return RacConfiguration; }
  protected bindGModelFactory() { return RacFactory; }
  protected override bindToolPaletteItemProvider() { return RacPalette; }
  protected override bindLabelEditValidator() { return RenameValidator; }

  protected override configureActionHandlers(binding: Parameters<DiagramModule['configureActionHandlers']>[0]): void {
    super.configureActionHandlers(binding);
    binding.add(RacActionHandler);
  }

  protected override configureOperationHandlers(binding: Parameters<DiagramModule['configureOperationHandlers']>[0]): void {
    super.configureOperationHandlers(binding);
    binding.add(GModelChangeBoundsOperationHandler);
    binding.add(GModelChangeRoutingPointsOperationHandler);
    binding.add(CreateRelationHandler);
    binding.add(CreateConceptHandler);
    binding.add(DeleteRelationHandler);
    binding.add(ReconnectRelationHandler);
    binding.add(RenameHandler);
  }
}

export type { GModelRoot };
