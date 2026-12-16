'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {relations, owner, add, remove, concept, apply} = require('./source-edit');
const trace = require('../../.rac/trace.net11.0.json');
const read = name => fs.readFileSync(path.join(__dirname, '../../examples/Saga/Saga.Rac', name), 'utf8');
const spec = read('Saga.Specification.cs'), requirements = read('Saga.Requirements.cs');

test('The class that declares a concept is found by name or by its Id attribute', () => {
  assert.deepEqual(owner(spec, 'FEAT_PAYMENT_RETRY').entries.map(entry => entry.text),
    ['Feature', 'IRequires<FEAT_COMPENSATION>', 'IControlledBy<RetrySwitch>', 'ISatisfies<REQ_006_Retry_Rejected_Payment_Once>',
      'ISatisfies<REQ_005_Request_Payment_Once_Per_Attempt>', 'ISatisfies<REQ_002_Commit_Each_Effect_Once>']);
  const measure = owner(spec, 'AC_COMP_003_Measure_Direct_Release');
  assert.equal(measure.name, 'DirectLatency');
  assert.deepEqual(measure.entries.map(entry => entry.text),
    ['LatencyMeasure<FEAT_COMPENSATION,REQ_009_Publish_Stock_Release_Within_SLA,WithoutRetry>', 'IWhenDisabled<RetrySwitch>']);
  assert.deepEqual(owner(requirements, 'RISK_001_Duplicate_Charge').entries.map(entry => entry.text), ['Risk']);
  assert.equal(owner(spec, 'NoSuchClass'), undefined);
  assert.equal(owner(spec, 'not an identifier'), undefined);
  // A name inside a comment or a string is not a declaration.
  assert.equal(owner('// class Ghost : Feature\nvar text = "class Ghost : Feature";', 'Ghost'), undefined);
  assert.deepEqual(owner('class Box<T>(int size) : Base<T>, IOne where T : class { }', 'Box').entries.map(entry => entry.text),
    ['Base<T>', 'IOne']);
});

test('A relation is added after the last base and removed without touching its neighbours', () => {
  const target = 'REQ_003_Release_Stock_Within_30_Seconds';
  const added = apply(spec, add(spec, 'FEAT_PAYMENT_RETRY', 'satisfies', target));
  assert.ok(added.includes('    ISatisfies<REQ_002_Commit_Each_Effect_Once>,\n    ISatisfies<' + target + '>\n{\n    public override string Title => "Retry a rejected payment once";') ||
    added.includes('ISatisfies<REQ_002_Commit_Each_Effect_Once>,\r\n    ISatisfies<' + target + '>\r\n{'));
  assert.equal(add(added, 'FEAT_PAYMENT_RETRY', 'satisfies', target), undefined, 'A declared relation is not added twice');
  assert.equal(apply(added, remove(added, 'FEAT_PAYMENT_RETRY', 'satisfies', target)), spec);
  const first = apply(spec, remove(spec, 'FEAT_PAYMENT_RETRY', 'requires', 'FEAT_COMPENSATION'));
  assert.ok(first.includes('class FEAT_PAYMENT_RETRY : Feature, IControlledBy<RetrySwitch>,'));
  const criterion = apply(spec, add(spec, 'AC_RETRY_001_Retry_Only_Once', 'whenEnabled', 'RetrySwitch'));
  assert.match(criterion, /class RetryFirstRejection : Process<FEAT_PAYMENT_RETRY>,[\s\S]{0,220}IVerifies<REQ_002_Commit_Each_Effect_Once>,\r?\n    IWhenEnabled<RetrySwitch>\r?\n\{/);
  const only = 'public sealed class RISK_002 : Risk;';
  const refined = apply(only, add(only, 'RISK_002', 'addresses', 'X'));
  assert.equal(refined, 'public sealed class RISK_002 : Risk,\n    IAddresses<X>;');
  assert.equal(apply(refined, remove(refined, 'RISK_002', 'addresses', 'X')), only);
  const bare = 'class Plain\n{\n}';
  const based = apply(bare, add(bare, 'Plain', 'requires', 'Other'));
  assert.equal(based, 'class Plain : IRequires<Other>\n{\n}');
  assert.equal(apply(based, remove(based, 'Plain', 'requires', 'Other')), bare);
  assert.equal(remove(spec, 'AC_COMP_003_Measure_Direct_Release', 'verifies', 'REQ_009_Publish_Stock_Release_Within_SLA'), undefined,
    'A relation that comes from a generic base is edited in the source');
  assert.equal(add(spec, 'FEAT_PAYMENT_RETRY', 'belongsTo', target), undefined);
  assert.equal(add(spec, 'FEAT_PAYMENT_RETRY', 'satisfies', 'Bad>, IEvil<X'), undefined);
});

test('Every declared relation of the Saga example can be removed and added back', () => {
  const names = new Map(trace.nodes.map(node => [node.id, node.name]));
  let checked = 0;
  for (const edge of trace.edges) {
    if (!relations[edge.relation] || !edge.from.startsWith('SAGA:')) continue;
    for (const text of [spec, requirements]) {
      const edit = remove(text, names.get(edge.from), edge.relation, names.get(edge.to));
      if (!edit) continue;
      const without = apply(text, edit);
      assert.ok(without.length < text.length);
      assert.ok(add(without, names.get(edge.from), edge.relation, names.get(edge.to)), JSON.stringify(edge));
      checked++;
    }
  }
  assert.ok(checked >= 30, 'Only ' + checked + ' relations were found in the source');
});

test('A new requirement or feature is appended as a compilable skeleton', () => {
  const edit = concept(requirements, 'requirement', 'REQ_013_Limit_Retries', 'The system shall "limit" retries.');
  const text = apply(requirements, edit);
  assert.ok(text.startsWith(requirements.trimEnd()));
  assert.match(text, /\r?\n\r?\npublic sealed class REQ_013_Limit_Retries : FunctionalRequirement\r?\n\{\r?\n    public override string Statement => "The system shall \\"limit\\" retries\.";/);
  assert.match(text, /public override Intent Intent => new\(Why: "[^"]+"\);\r?\n\}\r?\n$/);
  assert.match(apply(spec, concept(spec, 'feature', 'FEAT_REFUND', 'Refund an order')),
    /public sealed class FEAT_REFUND : Feature\r?\n\{\r?\n    public override string Title => "Refund an order";\r?\n\}\r?\n$/);
  assert.equal(concept(spec, 'feature', 'FEAT_PAYMENT_RETRY', 'x'), undefined, 'An existing name is refused');
  assert.equal(concept(spec, 'risk', 'RISK_9', 'x'), undefined);
});
