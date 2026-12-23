'use strict';
const vscode = require('vscode');
const assert = require('node:assert/strict');
exports.run = async function () {
  const folder = vscode.workspace.workspaceFolders[0].uri;
  const scratch = vscode.Uri.joinPath(folder, '.claude_tmp', 'host-' + process.pid);
  const result = process.env.RAC_TEST_RESULT ? vscode.Uri.file(process.env.RAC_TEST_RESULT) :
    vscode.Uri.joinPath(scratch, 'result.txt');
  await vscode.workspace.fs.createDirectory(scratch);
  try {
    const summary = await run();
    await vscode.workspace.fs.writeFile(result, Buffer.from(summary));
  } catch (error) {
    await vscode.workspace.fs.writeFile(result, Buffer.from(error.stack ?? String(error)));
    throw error;
  }
};

async function run() {
  const ext = vscode.extensions.getExtension('rac-local.rac-links');
  const api = await ext.activate();
  let target;
  const uri = vscode.Uri.joinPath(vscode.workspace.workspaceFolders[0].uri, 'examples/Saga/Saga.Rac/Saga.Specification.cs');
  const doc = await vscode.workspace.openTextDocument(uri);
  const position = doc.positionAt(doc.getText().indexOf('FEAT_PAYMENT_RETRY') + 2);
  const hover = async (at = position) => (await vscode.commands.executeCommand('vscode.executeHoverProvider', uri, at))
    .flatMap(h => h.contents).map(item => item.value ?? item).join('\n');
  const settings = vscode.workspace.getConfiguration('rac');
  const before = settings.inspect('diagramHover').globalValue;
  try {
    // The global Shift state belongs to whoever is typing on the machine while this test runs.
    await settings.update('diagramHover', 'off', vscode.ConfigurationTarget.Global);
    assert.ok(!(await hover()).includes('RaC relationship diagram'), 'Disabled hover should stay quiet');
    await settings.update('diagramHover', 'always', vscode.ConfigurationTarget.Global);
    const info = await hover();
    assert.ok(info.includes('command:rac.diagram'), 'Missing diagram link. ' + info.slice(0,200));
    target = JSON.parse(decodeURIComponent(info.match(/command:rac.diagram\?([^)]+)/)[1]))[0];
    const links = [...info.matchAll(/\[(RaC relationship diagram|Mermaid source)\]\(([^)]+)\)/g)];
    assert.ok(info.includes('RaC relationship diagram') && links.length === 2, info);
    assert.ok(links[0][2].startsWith('data:image/png;base64,'));
    const image = Buffer.from(links[0][2].split(',')[1].split('|')[0], 'base64');
    assert.equal(image.readUInt32BE(), 0x89504e47);
    const source = Buffer.from(await vscode.workspace.fs.readFile(vscode.Uri.parse(links[1][2]))).toString();
    assert.ok(source.includes('RetrySwitch') && source.includes('-->|controlledBy|') &&
      source.includes('AC-RETRY-001'), source);
  } finally {
    await settings.update('diagramHover', before, vscode.ConfigurationTarget.Global);
  }
  const defs = await vscode.commands.executeCommand('vscode.executeDefinitionProvider', uri, position);
  const locations = JSON.stringify(defs);
  assert.ok(locations.includes('OrderSaga.cs') && locations.includes('trace.net'), locations);
  // A preview tab is closed when the test explores a requirement in another file. Keep this document alive
  // through a long first build, so that its dirty flag and version are those of the editor being exercised.
  await vscode.window.showTextDocument(doc, {viewColumn: vscode.ViewColumn.One, preview: false});
  const config = vscode.workspace.getConfiguration('rac');
  const checks = config.inspect('checks').globalValue;
  const server = config.inspect('server').globalValue;
  // Edits are undone below, so the long check run is left out. The server is the build that RAC_EXECUTABLE names.
  await config.update('checks', 'manual', vscode.ConfigurationTarget.Global);
  await config.update('server', process.env.RAC_SERVER ?? 'host', vscode.ConfigurationTarget.Global);
  const original = doc.getText();
  let latency = 0;
  const wait = async (what, test) => {
    for (let i = 0; i < 150; i++) {
      if (await test()) return;
      await new Promise(resolve => setTimeout(resolve, 100));
    }
    const graph = api.diagrams.host.workspace?.live?.graph;
    assert.fail('Timed out: ' + what + ' ' + JSON.stringify({closed: doc.isClosed, dirty: doc.isDirty,
      restored: doc.getText() === original, version: doc.version, graph: graph?.version, state: graph?.state,
      active: vscode.window.activeTextEditor?.document.fileName, diagnostics: graph?.diagnostics.slice(0, 2)}));
  };
  const editorUndo = async (document = doc) => {
    await vscode.window.showTextDocument(document, {viewColumn: vscode.ViewColumn.One, preview: false});
    await vscode.commands.executeCommand('workbench.action.focusActiveEditorGroup');
    assert.equal(vscode.window.activeTextEditor?.document.uri.toString(), document.uri.toString());
    const version = document.version;
    await vscode.commands.executeCommand('undo');
    await wait('editor undo on ' + document.fileName, () => document.version > version);
  };
  try {
    // Open the diagram from a PHP product declaration, then reuse it for a method and a C# feature.
    const php = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(vscode.workspace.workspaceFolders[0].uri,
      'examples/Builder/Builder.PHP/packages/builder/src/AbstractBuilder.php'));
    assert.equal(php.languageId, 'php');
    const phpEditor = await vscode.window.showTextDocument(php, vscode.ViewColumn.One);
    const showPhp = async symbol => {
      const offset = php.getText().indexOf(symbol);
      assert.ok(offset >= 0, symbol);
      const at = php.positionAt(offset);
      phpEditor.selection = new vscode.Selection(at, at);
      await vscode.commands.executeCommand('rac.show');
    };
    // The server starts without a diagram, as with VS Code, and a diagram opened meanwhile waits for that same start.
    const prepared = api.diagrams.prepare(vscode.workspace.workspaceFolders[0]);
    await showPhp('AbstractBuilder');
    assert.equal(await prepared, api.diagrams.host.workspace);
    assert.ok(api.diagrams.host.workspace.live, 'The prepared workspace starts its server');
    const editor = api.diagrams;
    const {panel, client} = editor.diagram;
    const {host, connector, nodeId} = editor;
    const model = () => JSON.stringify(host.models.get(client) ?? {}, (key, value) => key === 'parent' ? undefined : value);
    const laidOut = () => host.layout.get(client) === false || /"routingPoints":\[\{/.test(model());
    await wait('PHP product diagram', () => host.focus.get(client) === 'BUILDER:PRODUCT' &&
      model().includes(nodeId('BUILDER:OP-BUILD')) && laidOut());
    await showPhp('buildAsync');
    await wait('PHP operation in the same diagram', () => host.focus.get(client) === 'BUILDER:OP-BUILD');
    // Diagram to PHP: the C# product declares Add, the projection on screen declares it in ListBuilder.php.
    await host.workspace.reveal('BUILDER:OP-LIST-BUILDER-ADD', vscode.ViewColumn.One, 'follow');
    const listBuilder = vscode.window.visibleTextEditors.find(e => e.document.uri.path.endsWith('/packages/builder/src/ListBuilder.php'));
    assert.ok(listBuilder, 'Selecting Add shows ListBuilder.php');
    assert.equal(listBuilder.viewColumn, vscode.ViewColumn.One);
    assert.equal(listBuilder.document.getText(listBuilder.selection), 'add');
    assert.match(listBuilder.document.lineAt(listBuilder.selection.start.line).text, /^\s*public function add\(/);
    // PHP to diagram: the cursor on that declaration names the same box, and the line below it none.
    assert.equal(await host.workspace.locate(listBuilder.document, listBuilder.selection.start), 'BUILDER:OP-LIST-BUILDER-ADD');
    assert.equal(await host.workspace.locate(listBuilder.document, listBuilder.selection.start.translate(1)), undefined);
    await vscode.window.showTextDocument(doc, {viewColumn: vscode.ViewColumn.One, preview: false});
    await vscode.commands.executeCommand('rac.diagram', target);
    await wait('C# feature diagram', () => panel.title === 'RaC · FEAT-PAYMENT-RETRY' &&
      model().includes(nodeId('SAGA:REQ-006')) && laidOut());
    const first = model();
    for (const text of ['RetrySwitch', 'controlledBy', 'Fuzz 256/256', 'Property 128/128', 'Seed 1729', 'PASSED retry local',
      'REQUIREMENT · REQ-006', '"type":"edge:checks"', '"type":"node:test"'])
      assert.ok(first.includes(text), 'Missing in the diagram: ' + text);
    assert.match(first, /Coverage \d+\/12/);
    assert.match(first, /Mutation \d+\/8/);
    assert.ok(!first.includes('"type":"node:evidence"'), 'A run is folded into its test box');

    // Explore another concept in the same panel, then a specification that nests its concepts.
    const second = doc.positionAt(doc.getText().indexOf('class FEAT_RESERVATION') + 8);
    await vscode.commands.executeCommand('rac.diagram', {resource: target.resource, line: second.line, column: second.character});
    await wait('second concept', () => panel.title === 'RaC · FEAT-RESERVATION' && model().includes('IgnoreForeignReservation'));
    assert.equal(editor.diagram.panel, panel);
    connector.dispatchAction({kind: 'racFocus', elementId: nodeId('SAGA')}, client);
    await wait('specification', () => panel.title === 'RaC · SAGA' && model().includes('"type":"node:group"'));
    assert.ok(!model().includes('"type":"edge:contains"'), 'A specification nests its concepts');
    // The relation map names each relation between kinds with its links and multiplicities, and opens its lanes.
    await vscode.commands.executeCommand('rac.map');
    await wait('relation map', () => panel.title === 'RaC · SAGA · relation map' && model().includes('"text":"verifies · 20"'));
    for (const text of ['"type":"node:kind"', '"text":"Requirement ×12"', '"type":"edge:map"', '"text":"1..3"', '"text":"0..5"'])
      assert.ok(model().includes(text), 'Missing in the relation map: ' + text);
    const mapped = 'm' + Buffer.from(JSON.stringify(['criterion', 'verifies', 'requirement'])).toString('base64url');
    connector.dispatchAction({kind: 'racFocus', elementId: mapped}, client);
    await wait('lanes of one relation', () => panel.title === 'RaC · SAGA · lanes · verifies · criterion · requirement' &&
      model().includes(nodeId('SAGA:AC-RES-002')));
    assert.ok(!model().includes('"type":"edge:checks"'), 'Lanes of one relation draw only that relation');
    await vscode.commands.executeCommand('rac.lanes');
    await wait('all lanes', () => panel.title === 'RaC · SAGA · lanes' && model().includes('"type":"edge:checks"'));
    assert.match(model(), /"cssClasses":\["rac","requirement","unlinked"\]/);
    // The editor's context menu shows the concept under the cursor in the open diagram.
    const requirements = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(uri, '..', 'Saga.Requirements.cs'));
    const shown = await vscode.window.showTextDocument(requirements, vscode.ViewColumn.One);
    const unlinked = requirements.positionAt(requirements.getText().indexOf('class REQ_004_') + 8);
    shown.selection = new vscode.Selection(unlinked, unlinked);
    await vscode.commands.executeCommand('rac.show');
    await wait('concept shown from the editor', () => panel.title === 'RaC · REQ-004' && editor.diagram.panel === panel);
    await vscode.commands.executeCommand('rac.spec');
    await wait('specification again', () => panel.title === 'RaC · SAGA' && model().includes('"type":"node:group"'));
    connector.dispatchAction({kind: 'racFocus', elementId: nodeId('SAGA:FEAT-PAYMENT-RETRY')}, client);
    await wait('back to the feature', () => panel.title === 'RaC · FEAT-PAYMENT-RETRY');

    // The diagram draws the live graph of rac lsp, which follows unsaved text.
    const live = host.workspace.live;
    assert.equal(live?.mode, process.env.RAC_SERVER ?? 'host');
    assert.equal(host.workspace.output.name, 'RaC');
    assert.equal(live.client.outputChannel, host.workspace.output, 'Server and diagram share the RaC log');
    await vscode.commands.executeCommand('rac.showOutput');
    if (!live.ready && live.graph?.state !== 'failed') {
      const blocked = await host.workspace.create('SAGA', 'feature', 'SAGA');
      assert.match(blocked.refusal, /starting|building|reading the sources/);
    }
    const protocolUri = live.client.code2ProtocolConverter.asUri(uri);
    assert.ok(!/^file:\/\/\/[a-z]%3a/i.test(protocolUri), protocolUri);
    assert.equal(live.client.protocol2CodeConverter.asUri(protocolUri).toString(), uri.toString());
    // The first read in a container includes restore and build.
    const deadline = Date.now() + (live.mode === 'container' ? 600000 : 120000);
    while (Date.now() < deadline && !host.workspace.serving && live.graph?.state !== 'failed') await new Promise(resolve => setTimeout(resolve, 100));
    assert.ok(host.workspace.serving, 'rac lsp is not running: ' + (live?.graph?.message ?? 'no graph'));
    const at = {uri: protocolUri, line: position.line, character: position.character};
    assert.equal(await live.request('rac/at', at), 'SAGA:FEAT-PAYMENT-RETRY',
      JSON.stringify({at, sites: live.graph.sites.filter(s => s.id === 'SAGA:FEAT-PAYMENT-RETRY').slice(0, 3),
        diagnostics: live.graph.diagnostics.slice(0, 2)}));
    const edgeIn = (from, relation, to) => () => live.graph.edges.some(e => e.from === from && e.relation === relation && e.to === to);
    const typed = 'ISatisfies<REQ_004_Cancel_Unanswered_Payments>';
    const header = 'IControlledBy<RetrySwitch>,';
    await vscode.window.showTextDocument(doc, {viewColumn: vscode.ViewColumn.One, preview: false});
    assert.equal(doc.isClosed, false);
    assert.ok(doc.getText().includes(header));
    // Warm up the incremental compilation before recording the second edit.
    const present = edgeIn('SAGA:FEAT-PAYMENT-RETRY', 'satisfies', 'SAGA:REQ-004');
    for (let attempt = 0; attempt < 2; attempt++) {
      const typing = new vscode.WorkspaceEdit();
      typing.insert(uri, doc.positionAt(original.indexOf(header) + header.length), ' ' + typed + ',');
      const before = performance.now();
      // Timestamp the graph notification itself. The polling interval below is only a timeout guard.
      let received;
      const changed = live.onChange(() => {
        if (received === undefined && present()) received = performance.now();
      });
      try {
        assert.ok(await vscode.workspace.applyEdit(typing));
        await wait('typed relation in the live graph', () => received !== undefined);
        latency = Math.round(received - before);
      } finally {
        changed.dispose();
      }
      await wait('typed relation drawn', () => model().includes(nodeId('SAGA:REQ-004')));
      assert.ok(doc.isDirty, 'A typed relation is not saved');
      await editorUndo();
      await wait('typing undone', () => doc.getText() === original && !present());
    }
    assert.ok(latency < 5000, 'The warm live graph took ' + latency + ' ms');

    // A diagnostic from /work must reach the host document, then clear when the editor undoes the typo.
    const broken = new vscode.WorkspaceEdit();
    broken.insert(uri, doc.positionAt(original.indexOf(header) + header.length), ' ISatisfies<REQ_Missing>,');
    assert.ok(await vscode.workspace.applyEdit(broken));
    const reported = () => vscode.languages.getDiagnostics(uri).some(d => d.source === 'RaC');
    await wait('diagnostic in the host editor', reported);
    await editorUndo();
    await wait('diagnostic cleared', () => !reported() && doc.getText() === original);

    // Diagram to source: declare a relation, then undo it. The edit is in the editor, unsaved, and starts no check run.
    const added = 'ISatisfies<REQ_003_Release_Stock_Within_30_Seconds>';
    const create = {kind: 'createEdge', isOperation: true, elementTypeId: 'edge:satisfies',
      sourceElementId: nodeId('SAGA:FEAT-PAYMENT-RETRY'), targetElementId: nodeId('SAGA:REQ-003')};
    connector.dispatchAction(create, client);
    await wait('relation written to the editor', () => doc.getText().includes('ISatisfies<REQ_002_Commit_Each_Effect_Once>,\n    ' + added) ||
      doc.getText().includes('ISatisfies<REQ_002_Commit_Each_Effect_Once>,\r\n    ' + added));
    assert.ok(doc.isDirty, 'A diagram edit is not saved');
    assert.ok(!host.workspace.running, 'A diagram edit starts no check run');
    const satisfies = 'e' + Buffer.from(JSON.stringify(['SAGA:FEAT-PAYMENT-RETRY', 'satisfies', 'SAGA:REQ-003'])).toString('base64url');
    await wait('relation drawn from the live graph', () => model().includes(satisfies));
    connector.dispatchAction({kind: 'glspUndo'}, client);
    await wait('diagram undo restores the text', () => doc.getText() === original && !model().includes(satisfies));
    // The text editor's undo works as well.
    connector.dispatchAction(create, client);
    await wait('relation written again', () => doc.getText().includes(added) && model().includes(satisfies));
    await editorUndo();
    await wait('editor undo restores the text', () => doc.getText() === original && !model().includes(satisfies));

    // Withdraw a declared relation, then undo it. A derived relation is refused.
    const existing = {from: 'SAGA:FEAT-PAYMENT-RETRY', relation: 'requires', to: 'SAGA:FEAT-COMPENSATION'};
    const edge = id => 'e' + Buffer.from(JSON.stringify([id.from, id.relation, id.to])).toString('base64url');
    await wait('graph read again', edgeIn(existing.from, existing.relation, existing.to));
    connector.dispatchAction({kind: 'deleteElement', isOperation: true, elementIds: [edge(existing)]}, client);
    await wait('relation removed from the source', () => doc.getText().includes('class FEAT_PAYMENT_RETRY : Feature, IControlledBy<RetrySwitch>'));
    await wait('removed relation leaves the diagram', () => !model().includes(edge(existing)));
    connector.dispatchAction({kind: 'glspUndo'}, client);
    await wait('undo restores the relation', () => doc.getText() === original && model().includes(edge(existing)));
    assert.match((await host.workspace.relate({from: 'SAGA:AC-RETRY-001', relation: 'belongsTo', to: 'SAGA:FEAT-RESERVATION'}, true)).refusal, /derived from the code/);
    assert.match((await host.workspace.relate({from: 'SAGA:REQ-006', relation: 'satisfies', to: 'SAGA:REQ-005'}, true)).refusal, /cannot declare/);

    // An edit computed on an older graph is refused, never applied at a shifted offset.
    const old = live.graph.version;
    const shifted = new vscode.WorkspaceEdit();
    shifted.insert(uri, new vscode.Position(0, 0), '// shifted\n');
    await vscode.workspace.applyEdit(shifted);
    const shiftedPosition = position.translate(1, 0);
    await wait('graph after the shift', () => live.graph.version > old &&
      host.workspace.at(doc, shiftedPosition) === 'SAGA:FEAT-PAYMENT-RETRY');
    await assert.rejects(live.request('rac/edit', {operation: {operation: 'addRelation', ...existing, relation: 'satisfies', to: 'SAGA:REQ-003'}, version: old}),
      error => error.code === -32801);
    await editorUndo();
    await wait('shift undone in the editor and graph', () => doc.getText() === original &&
      host.workspace.at(doc, position) === 'SAGA:FEAT-PAYMENT-RETRY');

    // A criterion declares its relations on the class tagged with its identifier.
    const criterion = {from: 'SAGA:AC-RETRY-001', relation: 'whenEnabled', to: 'SAGA:TOGGLE:RetrySwitch'};
    const declared = await host.workspace.relate(criterion, true);
    assert.equal(declared.refusal, undefined);
    assert.match(doc.getText(), /class RetryFirstRejection : Process<FEAT_PAYMENT_RETRY>,[\s\S]{0,220}IVerifies<REQ_002_Commit_Each_Effect_Once>,\r?\n    IWhenEnabled<RetrySwitch>/);
    await wait('criterion relation in the graph', edgeIn(criterion.from, criterion.relation, criterion.to));
    assert.equal((await host.workspace.apply(declared.inverse, {undo: true})).refusal, undefined);
    await wait('criterion relation undone', () => doc.getText() === original && !edgeIn(criterion.from, criterion.relation, criterion.to)());

    // A rename that keeps the stable ID applies at once and renames every reference; undo renames it back.
    const declaration = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(uri, '..', 'Saga.Requirements.cs'));
    const declarationText = declaration.getText();
    const renamed = await host.workspace.rename('SAGA:REQ-003', 'REQ_003_Release_Stock');
    assert.equal(renamed.refusal, undefined);
    assert.ok(declaration.getText().includes('class REQ_003_Release_Stock : FunctionalRequirement'));
    assert.ok(doc.getText().includes('ISatisfies<REQ_003_Release_Stock>,') && doc.isDirty && declaration.isDirty);
    await wait('rename in the graph', () => live.graph.nodes.some(n => n.id === 'SAGA:REQ-003' && n.name === 'REQ_003_Release_Stock'));
    assert.equal((await host.workspace.apply(renamed.inverse, {undo: true})).refusal, undefined);
    await wait('rename undone', () => doc.getText() === original && declaration.getText() === declarationText &&
      host.workspace.concept('SAGA:REQ-003')?.name === 'REQ_003_Release_Stock_Within_30_Seconds');

    // Change the product without saving. Every test that depends on Handle goes stale, and only those tests.
    const product = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(uri, '../../Saga.CSharp/OrderSaga.cs'));
    await vscode.window.showTextDocument(product, {viewColumn: vscode.ViewColumn.One, preview: false});
    const productText = product.getText();
    const switchAt = productText.indexOf('switch (message)');
    assert.ok(switchAt > 0);
    const stale = () => host.workspace.effective().nodes.filter(n => n.outdated).map(n => n.id).sort();
    const affected = Object.entries(host.workspace.trace.basis).filter(([, basis]) => basis['SAGA:OP-HANDLE']).map(([id]) => id).sort();
    assert.equal(affected.filter(id => id.startsWith('SAGA:TEST:Saga.Tests:')).length, 3);
    await wait('current results before editing Handle', () => stale().length === 0);
    const changeBody = new vscode.WorkspaceEdit();
    changeBody.insert(product.uri, product.positionAt(switchAt), 'if (message is null) return null; ');
    assert.ok(await vscode.workspace.applyEdit(changeBody));
    await wait('stale test boxes', () => model().includes('"outdated"') && stale().length > 0);
    assert.deepEqual(stale(), affected);
    await editorUndo(product);
    await wait('current results after undo', () => product.getText() === productText && stale().length === 0 && !model().includes('"outdated"'));

    // The test host uses its own layout file, even when the developer has already saved positions.
    const layoutUri = host.workspace.layout.uri;
    const boxId = nodeId('SAGA:REQ-006');
    const box = () => host.models.get(client).children.find(item => item.id === boxId);
    connector.dispatchAction({kind: 'changeBounds', isOperation: true,
      newBounds: [{elementId: boxId, newSize: box().size ?? {width: 320, height: 60}, newPosition: {x: 4321, y: 1234}}]}, client);
    const saved = () => vscode.workspace.fs.readFile(layoutUri).then(data => Buffer.from(data).toString(), () => '');
    await wait('position saved', async () => /SAGA:REQ-006: \{ x: 4321, y: 1234 \}/.test(await saved()));
    await vscode.workspace.fs.writeFile(layoutUri, Buffer.from((await saved()).replace('x: 4321', 'x: 3210')));
    await wait('position changed by hand', () => box()?.position?.x === 3210);

    // Source to diagram and back: the selections follow each other.
    const source = await vscode.window.showTextDocument(doc, vscode.ViewColumn.One);
    await host.workspace.reveal('SAGA:TOGGLE:RetrySwitch', vscode.ViewColumn.One, 'follow');
    assert.equal(source.document.getText(source.selection), 'RetrySwitch');
    assert.equal(host.workspace.at(doc, position), 'SAGA:FEAT-PAYMENT-RETRY');
    assert.equal(await host.workspace.locate(doc, position), 'SAGA:FEAT-PAYMENT-RETRY');
    // Click the focused Builder test while its file is hidden, then click it again after moving the caret.
    const changeItems = nodeId('BUILDER:TEST:AC-REFLIST-003');
    const criteria = vscode.Uri.joinPath(vscode.workspace.workspaceFolders[0].uri, 'examples/Builder/Builder.Rac/Builder.Criteria.cs');
    const preview = () => vscode.window.visibleTextEditors.find(e => e.document.uri.toString() === criteria.toString());
    connector.dispatchAction({kind: 'racFocus', elementId: changeItems}, client);
    await wait('Builder test box', () => model().includes(changeItems) && model().includes('ChangeItems'));
    panel.reveal(panel.viewColumn, false);
    await wait('diagram active', () => panel.active);
    assert.ok(!preview());
    for (let click = 0; click < 2; click++) {
      if (click) preview().selection = new vscode.Selection(0, 0, 0, 0);
      connector.dispatchAction({kind: 'racOpen', elementId: changeItems, preview: true}, client);
      await wait('ChangeItems declaration selected', () => {
        const shown = preview();
        return shown && shown.document.getText(shown.selection) === 'ChangeItems' &&
          shown.document.offsetAt(shown.selection.start) === shown.document.getText().indexOf('class ChangeItems') + 'class '.length;
      });
      assert.equal(preview().viewColumn, vscode.ViewColumn.One);
      assert.ok(panel.active, 'Preview keeps the diagram active');
    }
    connector.dispatchAction({kind: 'racOpen', elementId: changeItems}, client);
    await wait('Ctrl-click focuses the declaration', () => vscode.window.activeTextEditor?.document.uri.toString() === criteria.toString());
    // The original hover target can only reopen its diagram while the Saga source is visible.
    await vscode.window.showTextDocument(doc, vscode.ViewColumn.One);
    panel.dispose();
    await vscode.commands.executeCommand('rac.diagram', target);
    await wait('layout after reopening the diagram', () => {
      const reopened = editor.diagram?.client;
      return reopened && reopened !== client &&
        host.models.get(reopened)?.children.find(item => item.id === boxId)?.position?.x === 3210;
    });
    editor.diagram.panel.dispose();
  } finally {
    await api.diagrams.host.workspace?.live?.dispose();
    // Nothing was saved: the editors go back to the files on disk.
    for (const open of vscode.workspace.textDocuments)
      if (open.isDirty && open.uri.fsPath.startsWith(vscode.Uri.joinPath(uri, '..', '..').fsPath)) {
        await vscode.window.showTextDocument(open);
        await vscode.commands.executeCommand('workbench.action.files.revert');
      }
    await config.update('checks', checks, vscode.ConfigurationTarget.Global);
    await config.update('server', server, vscode.ConfigurationTarget.Global);
  }
  const editor = await vscode.window.showTextDocument(uri, vscode.ViewColumn.One);
  editor.selection = new vscode.Selection(position, position);
  await vscode.commands.executeCommand('rac.impact');
  const impact = vscode.window.activeTextEditor.document.getText();
  assert.ok(impact.includes('SAGA:TEST:AC-RETRY-001') && impact.includes('via resultOf'), impact);
  await vscode.commands.executeCommand('workbench.action.revertAndCloseActiveEditor');
  await designs(api);
  console.log('RaC VS Code hover and definitions passed.');
  return 'Passed: gated Mermaid hover, diagram model, focus changes, live graph (typed relation in ' + latency +
    ' ms), RaC output, diagnostics, unsaved edits, undo, refused stale edit, rename, stale results, layout, PHP Show and navigation, test navigation, definitions and impact; design views, requirement trace, and the rename, type and multiplicity of a system feature, each applied as one edit and undone.';
}

// The design path on the Saga system of the modeling tests: rac design serve derives it, and each design command runs as
// a user runs it, with the input box, the confirmation and the pick answered here. Nothing is saved.
async function designs(api) {
  const folder = vscode.workspace.workspaceFolders[0].uri;
  const models = vscode.Uri.joinPath(folder, 'tests/RaC.Modeling.Tests/Fixtures/Saga/models');
  const messages = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(models, 'system/SagaMessages.sysml'));
  const system = await vscode.workspace.openTextDocument(vscode.Uri.joinPath(models, 'system/Saga.sysml'));
  const original = messages.getText();
  const {window} = vscode;
  const stubbed = {showInputBox: window.showInputBox, showInformationMessage: window.showInformationMessage, showQuickPick: window.showQuickPick,
    showWarningMessage: window.showWarningMessage, showErrorMessage: window.showErrorMessage};
  const said = [];
  let answer;
  let picked;
  window.showInputBox = async () => answer;
  window.showInformationMessage = async (message, ...rest) => {
    said.push(message);
    return rest.includes('Apply') ? 'Apply' : undefined;
  };
  window.showWarningMessage = async message => { said.push('warning: ' + message); };
  window.showErrorMessage = async message => { said.push('error: ' + message); };
  window.showQuickPick = async (items, options) => {
    picked = {title: options?.title, item: (await items)[0]};
    return picked.item;
  };
  const wait = async (what, test, seconds = 30) => {
    for (let i = 0; i < seconds * 10; i++) {
      if (await test()) return;
      await new Promise(resolve => setTimeout(resolve, 100));
    }
    assert.fail('Timed out: ' + what + '. RaC said: ' + said.join(' | '));
  };
  const at = async (document, text, offset = 0) => {
    const editor = await window.showTextDocument(document, {viewColumn: vscode.ViewColumn.One, preview: false});
    const position = document.positionAt(document.getText().indexOf(text) + offset);
    editor.selection = new vscode.Selection(position, position);
  };
  // The texts of the diagram that is open, as the GLSP server last built it.
  const drawn = () => {
    const editor = api.diagrams;
    const texts = [];
    const walk = element => { if (element.text !== undefined) texts.push(element.text); (element.children ?? []).forEach(walk); };
    const model = editor.diagram && editor.host.models.get(editor.diagram.client);
    if (model) walk(model);
    return texts;
  };
  // One edit of the attribute attempt of RequestPayment, applied, then taken back by one undo.
  const edit = async (command, value, expected, row) => {
    await at(messages, 'attribute attempt : Integer', 'attribute '.length + 1);
    answer = value;
    const version = messages.version;
    await vscode.commands.executeCommand(command);
    await wait(command + ' applied', () => messages.version > version && messages.getText().includes(expected));
    // The diagram draws the classes again from the unsaved text.
    await wait(command + ' drawn', () => drawn().includes(row));
    assert.equal(system.isDirty, false, command + ' changed only SagaMessages.sysml');
    await window.showTextDocument(messages, {viewColumn: vscode.ViewColumn.One, preview: false});
    await vscode.commands.executeCommand('undo');
    await wait(command + ' undone', () => messages.getText() === original);
  };
  // The design server runs where the RaC server of this run does.
  const config = vscode.workspace.getConfiguration('rac');
  const server = config.inspect('server').globalValue;
  await config.update('server', process.env.RAC_SERVER ?? 'host', vscode.ConfigurationTarget.Global);
  try {
    const session = await api.design.session(vscode.Uri.joinPath(models, 'plans.yaml').fsPath);
    // In the container, rac is built before it serves.
    await wait('designs derived', () => session.state?.views?.length > 0, process.env.RAC_SERVER === 'container' ? 1200 : 60);

    await vscode.commands.executeCommand('rac.designViews');
    await wait('design views open', () => window.tabGroups.all.flatMap(group => group.tabs).some(tab => tab.label === 'RaC Designs'));

    await at(system, "requirement <'REQ-006'> retryRejectedPaymentOnce", "requirement <'REQ-006'> ".length + 2);
    await vscode.commands.executeCommand('rac.designTrace');
    await wait('trace picked', () => picked);
    assert.match(picked.title, /^RaC · Trace of SAGA:REQ-006/);
    await wait('trace opened', () => window.activeTextEditor?.document.uri.fsPath.toLowerCase() === vscode.Uri.parse(picked.item.item.location.uri).fsPath.toLowerCase());

    // The classes that hold RequestPayment, drawn by the diagram editor.
    const classes = session.state.views.find(view => view.graph?.nodes.some(node => node.name === 'RequestPayment'));
    assert.ok(classes, session.state.views.map(view => view.name).join(', '));
    await vscode.commands.executeCommand('rac.designDiagram', classes.name);
    await wait('design view drawn', () => drawn().includes('RequestPayment') && drawn().includes('attempt : Integer'));

    await edit('rac.designMultiplicity', '0..1', 'attribute attempt : Integer [0..1] {', 'attempt : Integer?');
    await edit('rac.designRetype', 'String', 'attribute attempt : String {', 'attempt : String');
    await edit('rac.designRename', 'tries', 'attribute tries : Integer {', 'tries : Integer');
    assert.ok(said.includes('Give attempt the multiplicity [0..1]') && said.includes('Type attempt by String') && said.includes('Rename attempt to tries'), said.join(' | '));

    // A proposal that the text no longer gives is not applied.
    await at(messages, 'attribute attempt : Integer', 'attribute '.length + 1);
    answer = '1..*';
    window.showInformationMessage = async (message, ...rest) => {
      said.push(message);
      if (!rest.includes('Apply')) return;
      const editor = await window.showTextDocument(messages, {viewColumn: vscode.ViewColumn.One, preview: false});
      await editor.edit(builder => builder.insert(new vscode.Position(0, 0), '// A change in between.\n'));
      // The server derives the new text a moment after the change.
      await new Promise(resolve => setTimeout(resolve, 1500));
      return 'Apply';
    };
    await vscode.commands.executeCommand('rac.designMultiplicity');
    await wait('stale proposal refused', () => said.some(message => message.startsWith('warning: Nothing was changed.')));
    assert.ok(!messages.getText().includes('[1..*]'));
    assert.ok(!said.some(message => message.startsWith('error: ')), said.join(' | '));
  } finally {
    Object.assign(window, stubbed);
    await config.update('server', server, vscode.ConfigurationTarget.Global);
    api.diagrams.diagram?.panel.dispose();
    for (const document of [messages, system])
      if (document.isDirty) {
        await window.showTextDocument(document);
        await vscode.commands.executeCommand('workbench.action.files.revert');
      }
  }
}
