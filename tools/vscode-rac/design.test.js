'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const model = require('./design-model');
const {Connection} = require('./design-rpc');

const repository = path.resolve(__dirname, '..', '..');
const manifest = path.join(repository, 'tests', 'RaC.Modeling.Tests', 'Fixtures', 'Saga', 'models', 'plans.yaml');
const system = path.join(path.dirname(manifest), 'system', 'Saga.sysml');
const uri = file => 'file:///' + file.replaceAll('\\', '/').replace(/^\//, '');

// The rac that the tests run: RAC_EXECUTABLE, else the Release build of RaC.Cli that scripts/Test-Solution.ps1 makes.
function rac() {
  const chosen = process.env.RAC_EXECUTABLE;
  if (chosen) return chosen.endsWith('.dll') ? {command: 'dotnet', args: [chosen]} : {command: chosen, args: []};
  for (const framework of ['net11.0', 'net10.0']) {
    const dll = path.join(repository, 'src', 'RaC.Cli', 'bin', 'Release', framework, 'rac.dll');
    if (fs.existsSync(dll)) return {command: 'dotnet', args: [dll]};
  }
}

test('the URIs of a workspace in the container are those of /work, both ways, values and keys', () => {
  const paths = model.mountedUris('file:///c%3A/code/Requirements');
  const sent = model.mapStrings({textDocument: {uri: 'file:///c%3A/code/Requirements/models/plans.yaml', text: 'file:///c%3A/code/Requirements'},
    other: 'file:///c%3A/code/RequirementsOther/a.sysml', outside: 'file:///d%3A/a.sysml'}, paths.toServer);
  assert.deepEqual(sent, {textDocument: {uri: 'file:///work/models/plans.yaml', text: 'file:///work'},
    other: 'file:///c%3A/code/RequirementsOther/a.sysml', outside: 'file:///d%3A/a.sysml'});
  // rac writes the drive as C:, and a key of a workspace edit is a URI too.
  assert.equal(paths.toServer('file:///C:/code/Requirements/a.sysml'), 'file:///work/a.sysml');
  assert.deepEqual(model.mapStrings({changes: {'file:///work/models/system/Saga.sysml': [{newText: 'waiting'}]}, uri: 'file:///workshop/a'}, paths.fromServer),
    {changes: {'file:///c%3A/code/Requirements/models/system/Saga.sysml': [{newText: 'waiting'}]}, uri: 'file:///workshop/a'});
});

test('a manifest gives a schema and a system', () => {
  assert.equal(model.isManifest('# Plans\nschema: 1\nsystem: system/Saga.sysml\nplans: []\n'), true);
  assert.equal(model.isManifest('name: ci\non: push\n'), false);
});

test('the ID under the cursor leads back from code to the system', () => {
  const line = '    public void Handle() => throw new NotImplementedException("SAGA:OP-HANDLE");';
  assert.equal(model.idAt(line, line.indexOf('OP-HANDLE')), 'SAGA:OP-HANDLE');
  assert.equal(model.idAt('# SAGA:AC-RETRY-001 fails until written', 2), 'SAGA:AC-RETRY-001');
  assert.equal(model.idAt('var x = 1;', 4), undefined);
});

test('a trace lists its places from the system to the tests, and only those with a location', () => {
  const at = line => ({uri: 'file:///w/a', range: {start: {line, character: 0}, end: {line, character: 1}}});
  const items = model.traceItems({
    requirement: {id: 'SAGA:REQ-006', name: 'retry', text: 'Retry once.', location: at(1)},
    satisfiedBy: [{id: 'action-handle', name: 'handle', keyword: 'action', location: at(2)}],
    realizations: [{target: 'Orders.uml#orders.operation.handle', plan: 'orders', operation: 'SAGA:OP-HANDLE', location: null}],
    verifications: [{id: 'SAGA:AC-RETRY-001', name: 'retryOnlyOnce', verdict: 'pending', location: at(3),
      interactions: [{target: 'Orders.uml#orders.scenario.x', location: at(4)}]}],
    code: [{id: 'SAGA:OP-HANDLE', file: 'Orders.CSharp/A.cs', text: 'throw', location: at(5)}],
    tests: [{id: 'SAGA:AC-RETRY-001', file: 'Orders.CSharp/T.cs', text: '// test', location: at(6)}]
  });
  assert.deepEqual(items.map(item => item.group + ' ' + item.label), [
    'requirement retry', 'system handle', 'system retryOnlyOnce', 'design orders.scenario.x', 'code Orders.CSharp/A.cs', 'tests Orders.CSharp/T.cs']);
});

test('a proposal says how many places change and what the designs gain', () => {
  const detail = model.proposalDetail({
    edit: {changes: {'file:///a': [{}, {}], 'file:///b': [{}]}},
    changes: Array.from({length: 14}, (_, index) => 'changed ' + index), diagnostics: []
  });
  assert.match(detail, /^3 places in 2 files\.\n\nThe designs change:\n· changed 0/);
  assert.match(detail, /· and 2 more$/);
});

test('the page of the views escapes text and runs no script', () => {
  const html = model.viewsHtml({version: 3, stale: true, message: 'Stale <now>', diagnostics: [{severity: 'error', code: 'sysml-syntax', message: 'a < b'}],
    views: [{name: 'Orders.retry.sequence', kind: 'sequence', text: 'sequenceDiagram\n  a-)b: <x>'}, {name: 'components', kind: 'components', text: 'flowchart LR'}]},
  new Map([['components', '<svg id="c"></svg>']]), 'vscode-resource:');
  assert.ok(html.indexOf('id="view-components"') < html.indexOf('id="view-Orders-retry-sequence"'), 'the system boundary comes first');
  assert.ok(html.includes('<svg id="c"></svg>'));
  assert.ok(html.includes('a-)b: &lt;x&gt;'));
  assert.ok(html.includes('Stale &lt;now&gt;') && html.includes('a &lt; b'));
  assert.ok(!html.includes('<script'));
  assert.match(html, /default-src 'none'/);
});

test('rac design serve derives the views of unsaved text and traces a requirement', {skip: !rac() && 'no build of rac: run scripts/Test-Solution.ps1 first'}, async () => {
  const {command, args} = rac();
  const log = {debug: () => {}, error: message => assert.fail(message)};
  const connection = new Connection(command, [...args, 'design', 'serve', manifest], path.dirname(manifest), log);
  try {
    const changed = [];
    let wake;
    connection.on('design/changed', state => { changed.push(state); wake?.(); });
    const next = match => new Promise(resolve => {
      const look = () => { const found = changed.find(match); if (found) resolve(found); else wake = look; };
      look();
    });
    await connection.request('initialize', {});
    connection.notify('initialized', {});
    const first = await next(state => state.state === 'ready');
    assert.ok(first.views.some(view => view.name === 'Orders.PaymentRetry.states' && view.kind === 'states'));

    // A buffer that renames a state: the view follows it, and the file on disk keeps its bytes.
    const before = fs.readFileSync(system);
    const text = before.toString('utf8').replace('state retrying {', 'state waiting {').replaceAll('then retrying', 'then waiting').replaceAll('first retrying', 'first waiting');
    connection.notify('textDocument/didOpen', {textDocument: {uri: uri(system), languageId: 'sysml', version: 1, text}});
    const edited = await next(state => state.views.some(view => view.name === 'Orders.PaymentRetry.states' && view.text.includes('"waiting"')));
    assert.equal(edited.state, 'ready');
    assert.deepEqual(fs.readFileSync(system), before);

    const trace = await connection.request('design/trace', {id: 'SAGA:REQ-006'});
    assert.equal(trace.requirement.id, 'SAGA:REQ-006');
    assert.deepEqual(trace.verifications.map(verification => verification.id), ['SAGA:AC-RETRY-001', 'SAGA:AC-RETRY-002']);
    assert.deepEqual(model.scenarioLines(trace.verifications[0]), [
      '1. payments sends firstRejection (PaymentRejected) to orders', '2. orders sends retry (RequestPayment) to payments', '3. payments sends sameRejectionAgain (PaymentRejected) to orders']);
  } finally {
    await connection.dispose();
    await Promise.race([connection.exited, new Promise(resolve => setTimeout(resolve, 5000))]);
  }
});
