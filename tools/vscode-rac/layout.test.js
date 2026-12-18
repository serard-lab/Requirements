'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const {viewKey, parseLayout, writeLayout, renameIds} = require('./layout');

test('views are named by kind and by what they show', () => {
  assert.equal(viewKey('SAGA:FEAT-PAYMENT-RETRY'), 'explore SAGA:FEAT-PAYMENT-RETRY');
  assert.equal(viewKey('SAGA'), 'spec SAGA');
  assert.equal(viewKey('map@SAGA'), 'map SAGA');
  assert.equal(viewKey('lanes@SAGA@verifies'), 'lanes SAGA@verifies');
});

test('a written file reads back, positions on one line each', () => {
  const views = {'explore SAGA:FEAT-PAYMENT-RETRY': {'SAGA:FEAT-PAYMENT-RETRY': {x: 0, y: 0}, 'SAGA:REQ-006': {x: 320, y: -40}},
    'spec SAGA': {'SAGA#requirement': {x: 14, y: 38}}};
  const text = writeLayout(views);
  assert.match(text, /^# yaml-language-server: \$schema=meta\/rac-layout\.schema\.json\n/);
  assert.match(text, /\n {4}SAGA:REQ-006: \{ x: 320, y: -40 \}\n/);
  assert.deepEqual(parseLayout(text), {views});
});

test('a file that does not match the schema is reported with its reason', () => {
  assert.deepEqual(parseLayout(''), {views: {}});
  assert.match(parseLayout('schema: 1\nviews: {\n').error, /^line \d+: /);
  assert.equal(parseLayout('schema: 2\n').error, 'schema must be 1.');
  assert.match(parseLayout('schema: 1\nviews:\n  explore A:B:\n    A:B: { x: 1 }\n').error, /A:B must be/);
  assert.match(parseLayout('schema: 1\nviews:\n  around A:\n    A: { x: 1, y: 2 }\n').error, /must be explore/);
  assert.match(parseLayout('schema: 1\nzoom: 2\n').error, /unknown key zoom/);
});

test('a rename moves the positions and the views of the changed IDs', () => {
  const views = {'explore SAGA:FEAT-PAYMENT-RETRY': {'SAGA:FEAT-PAYMENT-RETRY': {x: 1, y: 2}, 'SAGA:REQ-006': {x: 3, y: 4}},
    'lanes SAGA@verifies': {'SAGA:FEAT-PAYMENT-RETRY': {x: 5, y: 6}}};
  assert.deepEqual(renameIds(views, [{from: 'SAGA:FEAT-PAYMENT-RETRY', to: 'SAGA:FEAT-RETRY'}]), {
    'explore SAGA:FEAT-RETRY': {'SAGA:FEAT-RETRY': {x: 1, y: 2}, 'SAGA:REQ-006': {x: 3, y: 4}},
    'lanes SAGA@verifies': {'SAGA:FEAT-RETRY': {x: 5, y: 6}}});
});
