'use strict';
const assert = require('node:assert/strict');
const test = require('node:test');
const fs = require('node:fs');
const path = require('node:path');
const graph = require('./trace');
const root = path.join(__dirname, '../..');

test('Show in Diagram is available in both editors, while Roslyn rename stays in C#', () => {
  const menu = require('./package.json').contributes.menus['editor/context'];
  assert.equal(menu.find(item => item.command === 'rac.show').when, 'editorLangId == csharp || editorLangId == php');
  assert.equal(menu.find(item => item.command === 'rac.rename').when, 'editorLangId == csharp');
});

test('PHP declarations resolve within the component of their scaffold', () => {
  const trace = JSON.parse(fs.readFileSync(path.join(root, '.rac/trace.net11.0.json')));
  const project = path.join(root, 'examples/Builder/Builder.PHP');
  const scaffold = JSON.parse(fs.readFileSync(path.join(project, '.rac-scaffold.json')));
  const file = 'packages/builder/src/AbstractBuilder.php';
  const lines = fs.readFileSync(path.join(project, file), 'utf8').split(/\r?\n/);
  const at = text => graph.phpAt(trace, scaffold, file, lines, lines.findIndex(line => line.includes(text)));
  assert.equal(at('class AbstractBuilder'), 'BUILDER:PRODUCT');
  assert.equal(at('function reference('), 'BUILDER:OP-REFERENCE');
  assert.equal(at('function buildAsync('), 'BUILDER:OP-BUILD');
  assert.equal(at('function __construct('), undefined);
  assert.equal(at('@implements'), undefined);
  const foreign = {...scaffold, component: 'SAGA'};
  assert.equal(graph.phpAt(trace, foreign, file, lines, lines.findIndex(line => line.includes('class AbstractBuilder'))), undefined);
  const method = ['/**', ' * SAGA:OP-HANDLE', ' */', 'public function handle()'];
  assert.equal(graph.phpAt(trace, scaffold, file, method, 3), undefined);
  assert.equal(graph.phpAt(trace, foreign, file, [...method, '{}', 'public function other()'], 5), undefined);
  const acceptance = 'tests/Acceptance/AcBuild001Test.php';
  const testLines = fs.readFileSync(path.join(project, acceptance), 'utf8').split(/\r?\n/);
  assert.equal(graph.phpAt(trace, scaffold, acceptance, testLines, testLines.findIndex(line => line.includes('function check('))),
    'BUILDER:AC-BUILD-001');
});

test('A PHP cursor finds its concept through the scaffold of its projection', async () => {
  const trace = JSON.parse(fs.readFileSync(path.join(root, '.rac/trace.net11.0.json')));
  const read = async file => fs.readFileSync(path.join(root, file), 'utf8');
  const file = 'examples/Builder/Builder.PHP/packages/builder/src/ListBuilder.php';
  const lines = (await read(file)).split(/\r?\n/);
  const locate = (text, at = file) => graph.phpLocate(trace, at, lines, lines.findIndex(line => line.includes(text)), read);
  assert.equal(await locate('function add('), 'BUILDER:OP-LIST-BUILDER-ADD');
  assert.equal(await locate('function addBuilder('), 'BUILDER:OP-LIST-BUILDER-ADD-BUILDER');
  assert.equal(await locate('$this->values[] = $value;'), undefined);
  // A file outside a projection's sources, or a projection without a scaffold, declares nothing.
  assert.equal(await locate('function add(', 'examples/Builder/Builder.PHP/ListBuilder.php'), undefined);
  assert.equal(await locate('function add(', 'examples/Builder/Missing.PHP/packages/builder/src/ListBuilder.php'), undefined);
});

test('A diagram box finds its declaration in the PHP projection, as phpAt reads it', () => {
  const trace = JSON.parse(fs.readFileSync(path.join(root, '.rac/trace.net11.0.json')));
  const project = path.join(root, 'examples/Builder/Builder.PHP');
  const scaffold = JSON.parse(fs.readFileSync(path.join(project, '.rac-scaffold.json')));
  assert.deepEqual(graph.phpProject('examples/Builder/Builder.PHP/packages/builder/src/ListBuilder.php'),
    {root: 'examples/Builder/Builder.PHP', file: 'packages/builder/src/ListBuilder.php'});
  assert.deepEqual(graph.phpProject('examples/Builder/Builder.PHP/tests/Acceptance/AcBuild001Test.php'),
    {root: 'examples/Builder/Builder.PHP', file: 'tests/Acceptance/AcBuild001Test.php'});
  assert.equal(graph.phpProject('examples/Builder/Builder.PHP/composer.json'), undefined);
  const files = new Map(['packages/builder/src/AbstractBuilder.php', 'packages/builder/src/ListBuilder.php',
    'packages/builder/src/ReferenceList.php', 'tests/Acceptance/AcBuild001Test.php']
    .map(file => [file, fs.readFileSync(path.join(project, file), 'utf8').split(/\r?\n/)]));
  const declared = id => {
    const site = graph.phpSite(trace, scaffold, id, files);
    return site && site.file + ' ' + files.get(site.file)[site.line].slice(site.column, site.column + site.length);
  };
  // The C# product declares every Add. Each ID names one PHP method, in its own class.
  assert.equal(declared('BUILDER:OP-LIST-BUILDER-ADD'), 'packages/builder/src/ListBuilder.php add');
  assert.equal(declared('BUILDER:OP-LIST-BUILDER-ADD-BUILDER'), 'packages/builder/src/ListBuilder.php addBuilder');
  assert.equal(declared('BUILDER:OP-REFERENCE-LIST-ADD'), 'packages/builder/src/ReferenceList.php add');
  assert.equal(declared('BUILDER:OP-BUILD'), 'packages/builder/src/AbstractBuilder.php buildAsync');
  assert.equal(declared('BUILDER:PRODUCT'), 'packages/builder/src/AbstractBuilder.php AbstractBuilder');
  assert.equal(declared('BUILDER:AC-BUILD-001'), 'tests/Acceptance/AcBuild001Test.php AcBuild001Test');
  // Requirements live in the C# specification only, and another component's scaffold declares nothing here.
  assert.equal(declared('BUILDER:REQ-001'), undefined);
  assert.equal(graph.phpSite(trace, {...scaffold, component: 'SAGA'}, 'BUILDER:OP-BUILD', files), undefined);
});

for (const framework of ['net10.0', 'net11.0']) {
  test(framework + ' semantic index, scoped results and stale inputs', () => {
    const trace = JSON.parse(fs.readFileSync(path.join(root, '.rac', 'trace.' + framework + '.json')));
    assert.equal(trace.schema, 2);
    for (const file of Object.keys(trace.sources)) {
      assert.match(file, /^(examples|src|tests)\/[\w./-]+\.cs$/);
      assert.ok(!file.includes('..'));
    }
    const files = new Map(Object.keys(trace.sources).map(file => [file, fs.readFileSync(path.join(root, file))]));
    assert.ok(graph.current(trace, files));
    for (const site of trace.sites) {
      const text = files.get(site.file).toString().split('\n')[site.line];
      assert.ok(text.slice(site.column, site.column + site.length).trim());
      assert.equal(graph.at(trace, site.file, site.line, site.column), site.id);
      assert.notEqual(graph.at(trace, site.file, site.line, site.column + site.length), site.id);
    }
    const tests = trace.sites.filter(site => site.declaration && site.file.startsWith('tests/Saga.Tests/'));
    assert.equal(tests.length, 3);
    for (const site of tests) {
      const node = trace.nodes.find(n => n.id === site.id);
      assert.equal(node.kind, 'test');
      assert.equal(files.get(site.file).toString().split('\n')[site.line].slice(site.column, site.column + site.length), node.name);
      const edges = trace.edges.filter(e => e.from === site.id);
      assert.ok(edges.some(e => e.relation === 'calls' && e.to === 'SAGA:OP-HANDLE'));
      assert.ok(edges.some(e => e.relation === 'checks' && e.to.startsWith('SAGA:AC-')));
      assert.equal(graph.results(trace, site.id)[0].node.result.status, 'passed');
    }
    const killed = new Set();
    const unreached = [];
    for (const site of tests) {
      const {scores} = graph.results(trace, site.id)[0].node.result;
      const {coverage} = scores;
      assert.equal(coverage.file, 'examples/Saga/Saga.CSharp/OrderSaga.cs');
      assert.ok(coverage.total > 0 && coverage.covered > 0 && coverage.covered <= coverage.total);
      assert.equal(coverage.covered + coverage.missed.length, coverage.total);
      const source = files.get(coverage.file).toString().split('\n');
      for (const line of coverage.missed) assert.match(source[line - 1], /\S/);
      unreached.push(new Set(coverage.missed));
      assert.equal(scores.seed, 1729);
      assert.deepEqual(scores.fuzz, {passed:256, total:256});
      assert.deepEqual(scores.property, {passed:128, total:128});
      assert.equal(new Set([...scores.killed, ...scores.survived]).size, 8);
      assert.equal(scores.killed.length + scores.survived.length, 8);
      for (const mutant of scores.killed) killed.add(mutant);
    }
    assert.equal(killed.size, 8, 'The fixture should detect every seeded mutation across its methods');
    assert.deepEqual([...unreached[0]].filter(line => unreached.every(set => set.has(line))), [],
      'The fixture should reach every OrderSaga statement across its methods');
    const saga = 'examples/Saga/Saga.Rac/Saga.Specification.cs';
    const id = 'SAGA:REQ-006';
    const matches = graph.results(trace, id);
    assert.deepEqual(matches.map(m => m.node.name).sort(), ['ForeignRejectionCannotUseRetry','IgnoreStaleRejection','RetryFirstRejection','StaleRejectionCannotCancelRetry']);
    assert.ok(matches.every(m => m.node.result.status === 'passed' && m.node.result.scope === 'retry'));
    const foreign = graph.results(trace, 'SAGA:AC-RES-003');
    assert.deepEqual(foreign.map(r => r.node.result.scope).sort(), ['direct','retry']);
    assert.ok(foreign.every(r => r.node.name === 'IgnoreForeignReservation' && r.node.result.status === 'passed'));
    assert.equal(matches[0].node.result.scope, 'retry');
    assert.equal(matches[0].node.result.status, 'passed');
    assert.equal(matches[0].node.result.switches['SAGA:TOGGLE:RetrySwitch'], true);
    const names = graph.definitions(trace, id).map(d => d.node.name);
    for (const name of ['RetrySwitch', 'OrderContext', 'PaymentRetry', 'Handle', 'FEAT_PAYMENT_RETRY',
      'AC_RETRY_001_Retry_Only_Once', 'RetryFirstRejection'])
      assert.ok(names.includes(name), name);
    const results = graph.results(trace, 'SAGA:CONTEXT:OrderContext.PaymentRetry');
    assert.deepEqual(new Set(results.map(r => r.node.result.scope)), new Set(['direct', 'retry']));
    assert.equal(graph.results(trace, 'RESULT:AC-MAP-004')[0].count, 8);
    assert.ok(graph.results(trace, 'SAGA:REQ-009').every(r => r.node.result.status === 'pending'));
    assert.equal(graph.results(trace, 'SAGA:REQ-004').length, 0);
    assert.equal(graph.at(trace, saga, 0, 0), undefined);
    files.set(saga, Buffer.from('edited'));
    assert.equal(graph.current(trace, files), false);
  });
}
