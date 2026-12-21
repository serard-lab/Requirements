// The diagram client that runs in the webview: GLSP's editor with the RaC boxes, edges and gestures.
import 'reflect-metadata';
import {
  Action, ConsoleLogger, FitToScreenAction, IActionDispatcher, IActionHandler, Point, RenderingContext, SetModelAction, ToolPalette,
  UpdateModelAction, configureActionHandler, toDegrees, ContainerConfiguration, FeatureModule, GEdge, GEdgeView, GLabel, GLabelView, GModelElement, GNode,
  LogLevel, MouseListener, RoundedCornerNodeView, TYPES, bindAsService, bindOrRebind, configureDefaultModelElements,
  configureModelElement, editLabelFeature, findParentByFeature, initializeDiagramContainer, isSelectable
} from '@eclipse-glsp/client';
import { GLSPStarter } from '@eclipse-glsp/vscode-integration-webview';
import '@eclipse-glsp/vscode-integration-webview/css/glsp-vscode.css';
import '@vscode/codicons/dist/codicon.css';
import { Container, inject, injectable } from 'inversify';
import { VNode, h } from 'snabbdom';
import './diagram.css';

const kinds = ['spec', 'requirement', 'feature', 'criterion', 'test', 'evidence', 'operation', 'product',
  'precondition', 'artefact', 'context', 'property', 'risk', 'toggle', 'group', 'kind'];
const edges = ['satisfies', 'verifies', 'refines', 'derivedFrom', 'requires', 'addresses', 'controlledBy', 'whenEnabled',
  'whenDisabled', 'contains', 'belongsTo', 'boundTo', 'declaredOn', 'usesType', 'calls', 'checks', 'resultOf', 'assumes',
  'exercises', 'reads', 'map'];

// Click a test to preview its declaration. Ctrl-click any box to focus the source editor.
// Double-click a box to explore it. Double-click its name to rename it.
// In a relation map, double-click a kind or a relation to open its traceability lanes.
@injectable()
class RacMouseListener extends MouseListener {
  private pressedTest?: { id: string; x: number; y: number };

  protected box(target: GModelElement): GNode | undefined {
    const node = target instanceof GLabel ? target.parent : target instanceof GNode ? target : findParentByFeature(target, isSelectable);
    return node instanceof GNode && node.type !== 'node:group' ? node : undefined;
  }

  override doubleClick(target: GModelElement, _event: MouseEvent): Action[] {
    const edge = target instanceof GEdge ? target : target instanceof GLabel && target.parent instanceof GEdge ? target.parent : undefined;
    if (edge?.type === 'edge:map') return [{ kind: 'racFocus', elementId: edge.id } as Action];
    const node = this.box(target);
    return node && target.type !== 'label:name' ? [{ kind: 'racFocus', elementId: node.id } as Action] : [];
  }

  override mouseDown(target: GModelElement, event: MouseEvent): Action[] {
    this.pressedTest = undefined;
    const node = event.button === 0 && this.box(target);
    if (!node) return [];
    if (event.ctrlKey || event.metaKey) return [{ kind: 'racOpen', elementId: node.id } as Action];
    if (node.type === 'node:test' && !event.shiftKey && !event.altKey && event.detail <= 1)
      this.pressedTest = { id: node.id, x: event.clientX, y: event.clientY };
    return [];
  }

  override mouseMove(_target: GModelElement, event: MouseEvent): Action[] {
    const down = this.pressedTest;
    if (down && Math.hypot(event.clientX - down.x, event.clientY - down.y) > 4) this.pressedTest = undefined;
    return [];
  }

  override mouseUp(target: GModelElement, event: MouseEvent): Action[] {
    const down = this.pressedTest;
    this.pressedTest = undefined;
    if (!down || event.button !== 0 || this.box(target)?.id !== down.id) return [];
    return [{ kind: 'racOpen', elementId: down.id, preview: true } as Action];
  }
}

// A relation points from the concept that declares it to the concept it is about.
@injectable()
class RacEdgeView extends GEdgeView {
  protected override renderAdditionals(edge: GEdge, segments: Point[], _context: RenderingContext): VNode[] {
    if (segments.length < 2) return [];
    const from = segments[segments.length - 2], to = segments[segments.length - 1];
    const angle = toDegrees(Math.atan2(to.y - from.y, to.x - from.x));
    return [h('path', { ns: 'http://www.w3.org/2000/svg', class: { arrow: true },
      attrs: { d: 'M 0,0 L -10,-4.5 L -10,4.5 Z', transform: 'rotate(' + angle + ' ' + to.x + ' ' + to.y + ') translate(' + to.x + ' ' + to.y + ')' } })];
  }
}

// Show the whole neighbourhood whenever another concept is explored.
@injectable()
class FitOnFocus implements IActionHandler {
  @inject(TYPES.IActionDispatcher) protected dispatcher!: IActionDispatcher;
  protected focus?: unknown;

  handle(action: Action): void {
    const focus = ((action as SetModelAction).newRoot as { args?: Record<string, unknown> } | undefined)?.args?.focus;
    if (focus === this.focus) return;
    this.focus = focus;
    // A large model can still be measured when the first fit runs, so a second one settles the view.
    for (const delay of [350, 1400])
      setTimeout(() => this.dispatcher.dispatch(FitToScreenAction.create([], { animate: true, padding: 24, maxZoom: 1.2 })), delay);
  }
}

// A trace-only panel has no relation tools yet. Ask again on model updates until the server supplies them.
@injectable()
class LivePalette extends ToolPalette {
  protected override async setPaletteItems(): Promise<void> {
    await super.setPaletteItems();
    if (!this.paletteItems.some(group => group.id === 'relations' && group.children?.length)) this.dynamic = true;
  }
}

const racModule = new FeatureModule((bind, unbind, isBound, rebind) => {
  const context = { bind, unbind, isBound, rebind };
  bindOrRebind(context, ToolPalette).to(LivePalette).inSingletonScope();
  bindOrRebind(context, TYPES.ILogger).to(ConsoleLogger).inSingletonScope();
  bindOrRebind(context, TYPES.LogLevel).toConstantValue(LogLevel.warn);
  configureDefaultModelElements(context);
  for (const kind of kinds) configureModelElement(context, 'node:' + kind, GNode, RoundedCornerNodeView);
  for (const relation of edges) configureModelElement(context, 'edge:' + relation, GEdge, RacEdgeView);
  // The views of the designs: one type of box and of edge, told apart by their classes.
  configureModelElement(context, 'node:design', GNode, RoundedCornerNodeView);
  configureModelElement(context, 'edge:design', GEdge, RacEdgeView);
  configureModelElement(context, 'label:kind', GLabel, GLabelView, { disable: [editLabelFeature] });
  configureModelElement(context, 'label:row', GLabel, GLabelView, { disable: [editLabelFeature] });
  configureModelElement(context, 'label:edge', GLabel, GLabelView, { disable: [editLabelFeature] });
  configureModelElement(context, 'label:end', GLabel, GLabelView, { disable: [editLabelFeature] });
  configureModelElement(context, 'label:fixed', GLabel, GLabelView, { disable: [editLabelFeature] });
  configureModelElement(context, 'label:name', GLabel, GLabelView, { enable: [editLabelFeature] });
  bindAsService(context, TYPES.MouseListener, RacMouseListener);
  configureActionHandler(context, SetModelAction.KIND, FitOnFocus);
  configureActionHandler(context, UpdateModelAction.KIND, FitOnFocus);
});

class RacStarter extends GLSPStarter {
  protected createContainer(...configuration: ContainerConfiguration): Container {
    return initializeDiagramContainer(new Container(), racModule, ...configuration);
  }
}

// A failure in the editor is shown in the panel, where a blank diagram would say nothing.
function report(error: unknown): void {
  const note = document.createElement('pre');
  note.className = 'rac-error';
  note.textContent = String((error as Error)?.stack ?? error);
  document.body.append(note);
}
window.addEventListener('error', event => report(event.error ?? event.message));
window.addEventListener('unhandledrejection', event => report(event.reason));

new RacStarter();
