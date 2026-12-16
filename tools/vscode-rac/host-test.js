'use strict';
const vscode = require('vscode');
const assert = require('node:assert/strict');
exports.run = async function () {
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
    await settings.update('diagramHover', 'shift', vscode.ConfigurationTarget.Global);
    assert.ok(!(await hover()).includes('RaC relationship diagram'), 'Unmodified hover should stay quiet');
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
  await vscode.window.showTextDocument(doc);
  const config = vscode.workspace.getConfiguration('rac');
  const checks = config.inspect('checks').globalValue;
  // Edits are undone below, so the long check run is left out.
  await config.update('checks', 'manual', vscode.ConfigurationTarget.Global);
  const original = doc.getText();
  const wait = async (what, test) => {
    for (let i = 0; i < 150; i++) {
      if (await test()) return;
      await new Promise(resolve => setTimeout(resolve, 100));
    }
    assert.fail('Timed out: ' + what);
  };
  try {
    await vscode.commands.executeCommand('rac.diagram', target);
    const editor = api.diagrams;
    const {panel, client} = editor.diagram;
    assert.equal(panel.title, 'RaC · FEAT-PAYMENT-RETRY');
    const {host, connector, nodeId} = editor;
    const model = () => JSON.stringify(host.models.get(client) ?? {}, (key, value) => key === 'parent' ? undefined : value);
    const laidOut = () => host.layout.get(client) === false || /"routingPoints":\[\{/.test(model());
    await wait('first model', () => model().includes(nodeId('SAGA:REQ-006')) && laidOut());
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

    // Diagram to source: declare a relation, then undo it.
    const added = 'ISatisfies<REQ_003_Release_Stock_Within_30_Seconds>';
    const create = {kind: 'createEdge', isOperation: true, elementTypeId: 'edge:satisfies',
      sourceElementId: nodeId('SAGA:FEAT-PAYMENT-RETRY'), targetElementId: nodeId('SAGA:REQ-003')};
    connector.dispatchAction(create, client);
    await wait('relation written to the source', () => doc.getText().includes('ISatisfies<REQ_002_Commit_Each_Effect_Once>,\n    ' + added) ||
      doc.getText().includes('ISatisfies<REQ_002_Commit_Each_Effect_Once>,\r\n    ' + added));
    await wait('diagram edit saved', () => !doc.isDirty);
    await wait('pending relation drawn', () => /"cssClasses":\[[^\]]*"satisfies"[^\]]*"pending"/.test(model()) && model().includes(nodeId('SAGA:REQ-003')));
    assert.equal(host.workspace.added.length, 1);
    connector.dispatchAction({kind: 'glspUndo'}, client);
    await wait('undo restores the source', () => doc.getText() === original);
    await wait('undo clears the pending edit', () => !host.workspace.pending);

    // Withdraw a declared relation, then undo it. A derived relation is refused.
    const existing = {from: 'SAGA:FEAT-PAYMENT-RETRY', relation: 'requires', to: 'SAGA:FEAT-COMPENSATION'};
    const edge = id => 'e' + Buffer.from(JSON.stringify([id.from, id.relation, id.to])).toString('base64url');
    connector.dispatchAction({kind: 'deleteElement', isOperation: true, elementIds: [edge(existing)]}, client);
    await wait('relation removed from the source', () => doc.getText().includes('class FEAT_PAYMENT_RETRY : Feature, IControlledBy<RetrySwitch>'));
    await wait('removed relation leaves the diagram', () => !model().includes(edge(existing)));
    connector.dispatchAction({kind: 'glspUndo'}, client);
    await wait('undo restores the relation', () => doc.getText() === original && model().includes(edge(existing)));
    assert.match(await host.workspace.relate({from: 'SAGA:AC-RETRY-001', relation: 'belongsTo', to: 'SAGA:FEAT-RESERVATION'}, true), /derived from the code/);
    assert.match(await host.workspace.relate({from: 'SAGA:REQ-006', relation: 'satisfies', to: 'SAGA:REQ-005'}, true), /cannot declare/);

    // A criterion declares its relations on the class tagged with its identifier.
    const criterion = {from: 'SAGA:AC-RETRY-001', relation: 'whenEnabled', to: 'SAGA:TOGGLE:RetrySwitch'};
    assert.equal(await host.workspace.relate(criterion, true), undefined);
    assert.match(doc.getText(), /class RetryFirstRejection : Process<FEAT_PAYMENT_RETRY>,[\s\S]{0,220}IVerifies<REQ_002_Commit_Each_Effect_Once>,\r?\n    IWhenEnabled<RetrySwitch>/);
    assert.equal(await host.workspace.relate(criterion, false), undefined);
    assert.equal(doc.getText(), original);

    // Source to diagram and back: the selections follow each other.
    const source = await vscode.window.showTextDocument(doc, vscode.ViewColumn.One);
    await host.workspace.reveal('SAGA:TOGGLE:RetrySwitch', vscode.ViewColumn.One, true);
    assert.equal(source.document.getText(source.selection), 'RetrySwitch');
    await wait('trace current again after the undo', () => !host.workspace.stale);
    assert.equal(host.workspace.at(doc, position), 'SAGA:FEAT-PAYMENT-RETRY');
    panel.dispose();
  } finally {
    if (doc.getText() !== original) {
      const all = new vscode.WorkspaceEdit();
      all.replace(uri, new vscode.Range(doc.positionAt(0), doc.positionAt(doc.getText().length)), original);
      await vscode.workspace.applyEdit(all);
      await doc.save();
    }
    await config.update('checks', checks, vscode.ConfigurationTarget.Global);
  }
  const editor = await vscode.window.showTextDocument(uri, vscode.ViewColumn.One);
  editor.selection = new vscode.Selection(position, position);
  await vscode.commands.executeCommand('rac.impact');
  const impact = vscode.window.activeTextEditor.document.getText();
  assert.ok(impact.includes('SAGA:TEST:AC-RETRY-001') && impact.includes('via resultOf'), impact);
  await vscode.commands.executeCommand('workbench.action.revertAndCloseActiveEditor');
  console.log('RaC VS Code hover and definitions passed.');
  await vscode.workspace.fs.writeFile(vscode.Uri.joinPath(vscode.workspace.workspaceFolders[0].uri,
    '.rac', 'host-test.txt'), Buffer.from('Passed: gated Mermaid hover, diagram editor model, focus changes, relation create, delete and undo in the C# source, definitions and impact ' + new Date().toISOString()));
};
