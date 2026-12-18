'use strict';
// The format of .rac-layout.local.yaml, this computer's box positions in the RaC diagram. Schema:
// meta/rac-layout.schema.json.
const YAML = require('yaml');

const header = '# yaml-language-server: $schema=meta/rac-layout.schema.json\n' +
  "# This computer's box positions, by stable ID. Ignored by Git.\n";

// A view is named by its kind and by the concept or specification it shows: explore SAGA:FEAT-X, spec SAGA,
// map SAGA, lanes SAGA@verifies.
function viewKey(focus) {
  const at = focus.indexOf('@');
  if (at > 0 && ['map', 'lanes'].includes(focus.slice(0, at))) return focus.slice(0, at) + ' ' + focus.slice(at + 1);
  return (focus.includes(':') ? 'explore ' : 'spec ') + focus;
}

const isPoint = value => typeof value === 'object' && value !== null && Object.keys(value).length === 2 &&
  Number.isFinite(value.x) && Number.isFinite(value.y);

// The views of a file, or the reason it does not match the schema, with its line when YAML gives one.
function parseLayout(text) {
  const document = YAML.parseDocument(text, {prettyErrors: true});
  if (document.errors.length) {
    const error = document.errors[0];
    return {error: 'line ' + (error.linePos?.[0].line ?? '?') + ': ' + error.message.split('\n')[0]};
  }
  const data = document.toJS() ?? {schema: 1};
  if (typeof data !== 'object' || Array.isArray(data) || data.schema !== 1) return {error: 'schema must be 1.'};
  for (const key of Object.keys(data)) if (!['schema', 'views'].includes(key)) return {error: 'unknown key ' + key + '.'};
  const views = data.views ?? {};
  if (typeof views !== 'object' || Array.isArray(views)) return {error: 'views must map each view to its boxes.'};
  for (const [view, boxes] of Object.entries(views)) {
    if (!/^(explore|spec|map|lanes) \S+$/.test(view)) return {error: 'the view ' + view + ' must be explore, spec, map or lanes, and what it shows.'};
    if (typeof boxes !== 'object' || boxes === null || Array.isArray(boxes)) return {error: view + ' must map stable IDs to { x, y }.'};
    for (const [id, point] of Object.entries(boxes))
      if (!isPoint(point)) return {error: view + ' · ' + id + ' must be { x: <number>, y: <number> }.'};
  }
  return {views};
}

function writeLayout(views) {
  const document = new YAML.Document({schema: 1, views});
  YAML.visit(document, {Map(_, node) { if (node.items.length === 2 && node.has('x') && node.has('y')) node.flow = true; }});
  return header + document.toString({lineWidth: 0});
}

// Stable IDs that a rename changed, in the views' names and their boxes.
function renameIds(views, changes) {
  const map = new Map(changes.map(change => [change.from, change.to]));
  const renamed = text => text.replace(/[^\s@#]+/g, part => map.get(part) ?? part);
  return Object.fromEntries(Object.entries(views).map(([view, boxes]) =>
    [renamed(view), Object.fromEntries(Object.entries(boxes).map(([id, point]) => [renamed(id), point]))]));
}
module.exports = {viewKey, parseLayout, writeLayout, renameIds};
