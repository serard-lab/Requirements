'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const {diagram} = require('./diagram');
const {render} = require('./dist/render.cjs');
const trace = require('../../.rac/trace.net11.0.json');

test('Mermaid preserves relation names and direction and groups repeated peers', () => {
  const source = diagram(trace, 'SAGA:FEAT-PAYMENT-RETRY');
  assert.match(source, /N\d+ -->\|belongsTo\| N0/);
  assert.match(source, /N0 -->\|controlledBy\| N\d+/);
  assert.match(source, /REQ-002<br\/>REQ-005<br\/>REQ-006/);
  assert.doesNotMatch(source, /contains/);
  const mapped = diagram(trace, 'RESULT:TEST:AC-MAP-004');
  assert.match(mapped, /N0\["TEST<br\/>[^"]*PASSED default local x8/);
  assert.doesNotMatch(mapped, /resultOf|EVIDENCE/);
});

test('All indexed symbols produce a local PNG without invalid Mermaid syntax', async () => {
  for (const id of Object.keys(trace.links)) {
    const {data, width} = await render(diagram(trace, id));
    assert.equal(data.readUInt32BE(), 0x89504e47, id);
    assert.ok(width > 0 && width <= 570, id);
  }
});


test('Every concept has a view that starts with it, and each folded run stays inside a drawn test', () => {
  const {view} = require('./diagram');
  for (const {id} of trace.nodes) {
    const drawn = view(trace, id);
    assert.equal(drawn.focus, id);
    assert.equal(drawn.nodes[0].id, id);
    const ids = drawn.nodes.map(node => node.id);
    assert.equal(new Set(ids).size, ids.length, id);
    for (const edge of drawn.edges) assert.ok(ids.includes(edge.from) && ids.includes(edge.to), id);
    for (const node of drawn.nodes) {
      const run = trace.nodes.find(n => n.id === node.id);
      assert.ok(node.id === id || !run.result, 'A run is drawn only when it is the selected concept: ' + node.id);
    }
  }
  assert.equal(view(trace, 'SAGA:NO-SUCH-CONCEPT'), undefined);
});

test('Feature views show only their own verification paths and scoped evidence', () => {
  const {view} = require('./diagram');
  const retry = view(trace, 'SAGA:FEAT-PAYMENT-RETRY');
  assert.equal(retry.summary, '4 passed');
  const names = retry.nodes.map(node => node.title);
  assert.ok(names.includes('IgnoreStaleRejection') && names.includes('RetrySwitch'));
  const foreign = retry.nodes.find(node => node.title === 'ForeignRejectionCannotUseRetry');
  assert.match(foreign.rows[0], /^OrderSagaRetryTests\.cs:\d+$/);
  assert.equal(foreign.status, 'passed');
  assert.equal(foreign.site.file, 'tests/Saga.Tests/OrderSagaRetryTests.cs');
  assert.ok(retry.edges.some(edge => edge.relation === 'checks'));
  assert.ok(!retry.edges.some(edge => edge.relation === 'resultOf'));
  assert.ok(!retry.nodes.some(node => node.kind === 'evidence'));
  assert.deepEqual(retry.nodes.find(node => node.title === 'RetryFirstRejection').rows.slice(1), ['PASSED retry local']);
  assert.equal(retry.nodes.find(node => node.id === 'SAGA:REQ-006').label, 'REQ-006');
  assert.equal(view(trace, 'SAGA:FEAT-RESERVATION').summary, '7 passed');
  assert.equal(view(trace, 'SAGA:REQ-006').summary, '4 passed');
  const comp = view(trace, 'SAGA:FEAT-COMPENSATION');
  assert.equal(comp.summary, '2 passed · 6 pending');
  assert.ok(comp.nodes.some(node => node.status === 'pending' && node.rows.includes('PENDING direct local')));
  const run = trace.edges.find(edge => edge.relation === 'resultOf' && edge.to === 'SAGA:TEST:AC-RETRY-001').from;
  const selected = view(trace, run);
  assert.equal(selected.nodes[0].kind, 'evidence');
  assert.match(selected.nodes[0].title, /^PASSED retry local/);
  assert.deepEqual(selected.edges, [{from: run, relation: 'resultOf', to: 'SAGA:TEST:AC-RETRY-001'}]);
});

test('A specification nests its concepts instead of drawing one edge to each', () => {
  const {view} = require('./diagram');
  const spec = view(trace, 'SAGA');
  assert.deepEqual(spec.edges, []);
  assert.equal(spec.nodes[0].parent, undefined);
  assert.ok(spec.nodes.length > 40);
  for (const node of spec.nodes.slice(1)) assert.equal(node.parent, 'SAGA', node.id);
  const feature = view(trace, 'SAGA:FEAT-COMPENSATION');
  assert.ok(feature.nodes.every(node => !node.parent));
  assert.ok(feature.edges.some(edge => edge.from === 'SAGA' && edge.relation === 'contains'));
  // A concept that is not related to the selected one is drawn when the caller asks for it.
  const extra = view(trace, 'SAGA:FEAT-PAYMENT-RETRY', ['SAGA:REQ-004']);
  assert.ok(extra.nodes.some(node => node.id === 'SAGA:REQ-004'));
});

test('Test boxes hold their runs, seed, case scores, statement coverage and surviving mutants', () => {
  const {view, scoreLines} = require('./diagram');
  const rows = view(trace, 'SAGA:FEAT-PAYMENT-RETRY').nodes.flatMap(node => node.rows);
  for (const score of ['PASSED retry local', 'Seed 1729', 'Fuzz 256/256 (100%)', 'Property 128/128 (100%)',
    'Coverage 8/12 (66.7%)', 'Missed OrderSaga.cs 43-44, 46-47', 'Coverage 12/12 (100%)',
    'Mutation 3/8 (37.5%)', 'Mutation 5/8 (62.5%)', 'Survived', 'cancel before release'])
    assert.ok(rows.includes(score), score);
  assert.deepEqual(scoreLines(), []);
  assert.deepEqual(scoreLines({fuzz:{passed:2,total:3},property:{passed:0,total:1},killed:[],survived:[]}),
    ['Fuzz 2/3 (66.7%)', 'Property 0/1 (0%)', 'Coverage not run', 'Mutation not run']);
  assert.deepEqual(scoreLines({seed:7, fuzz:{passed:1,total:1}, property:{passed:1,total:1},
    coverage:{file:'src/<b>.cs', covered:1, total:4, missed:[3,4,9]}, killed:['a'], survived:['x"]; y']}),
    ['Seed 7', 'Fuzz 1/1 (100%)', 'Property 1/1 (100%)', 'Coverage 1/4 (25%)', 'Missed b .cs 3-4, 9',
      'Mutation 1/2 (50%)', 'Survived', 'x    y']);
  assert.doesNotMatch(diagram(trace, 'SAGA:TEST:AC-RETRY-001'), /Mutation/);
});

test('A relation map draws one box per kind and names each relation with its links and multiplicities', () => {
  const {relationMap, parseView, viewId, specOf, multiplicity} = require('./diagram');
  assert.deepEqual([multiplicity([]), multiplicity([1, 1]), multiplicity([0, 3, 1])], ['0', '1', '0..3']);
  assert.deepEqual(parseView('lanes@SAGA@verifies@criterion@requirement'),
    {mode: 'lanes', spec: 'SAGA', relation: 'verifies', from: 'criterion', to: 'requirement'});
  assert.equal(parseView('SAGA:REQ-001'), undefined);
  assert.equal(viewId('lanes', 'SAGA', '', 'test'), 'lanes@SAGA@@test');
  assert.equal(viewId('map', 'SAGA'), 'map@SAGA');
  assert.equal(specOf('map@SAGA'), 'SAGA');
  assert.equal(specOf('SAGA:REQ-001'), 'SAGA');
  const map = relationMap(trace, 'SAGA');
  const count = kind => map.kinds.find(item => item.kind === kind).count;
  assert.deepEqual([count('requirement'), count('criterion'), count('test')], [12, 11, 14]);
  const link = (from, relation, to) => map.links.find(l => l.from === from && l.relation === relation && l.to === to);
  // Each criterion verifies 1 to 3 requirements, and a requirement is verified by up to 5 criteria.
  assert.deepEqual(link('criterion', 'verifies', 'requirement'), {from: 'criterion', relation: 'verifies', to: 'requirement',
    count: 20, view: 'lanes@SAGA@verifies@criterion@requirement', perSource: '1..3', perTarget: '0..5'});
  assert.equal(link('test', 'checks', 'criterion').perTarget, '1..2');
  assert.ok(!map.links.some(l => l.relation === 'contains'));
  assert.equal(relationMap(trace, 'NO-SUCH-SPEC'), undefined);
});

test('Traceability lanes draw every concept of the chosen kinds and count its links per relation', () => {
  const {lanes} = require('./diagram');
  const all = lanes(trace, 'lanes@SAGA');
  const ids = all.nodes.map(node => node.id);
  for (const edge of all.edges) assert.ok(ids.includes(edge.from) && ids.includes(edge.to));
  assert.ok(all.edges.every(edge => ['checks', 'verifies', 'satisfies', 'addresses', 'refines', 'derivedFrom'].includes(edge.relation)));
  // Tests come first so that the layout reads from tests to requirements.
  assert.equal(all.nodes[0].kind, 'test');
  const req = id => all.nodes.find(node => node.id === id);
  assert.deepEqual(req('SAGA:REQ-002').rows, ['← verifies 5', '← satisfies 3', '← refines 1', '← derivedFrom 1']);
  // A requirement without a criterion or a feature stands out.
  assert.equal(req('SAGA:REQ-004').unlinked, true);
  assert.equal(req('SAGA:REQ-006').unlinked, false);
  const one = lanes(trace, 'lanes@SAGA@verifies@criterion@requirement');
  assert.equal(one.edges.length, 20);
  assert.deepEqual([...new Set(one.nodes.map(node => node.kind))], ['criterion', 'requirement']);
  const kind = lanes(trace, 'lanes@SAGA@@toggle');
  assert.ok(kind.edges.every(edge => edge.to === 'SAGA:TOGGLE:RetrySwitch' || edge.from === 'SAGA:TOGGLE:RetrySwitch'));
  assert.equal(lanes(trace, 'map@SAGA'), undefined);
});
