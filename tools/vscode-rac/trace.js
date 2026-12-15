'use strict';
const crypto = require('node:crypto');

function at(trace, file, line, column) {
  return trace.sites.find(s => s.file === file && s.line === line &&
    column >= s.column && column < s.column + s.length)?.id;
}

function definitions(trace, id) {
  const links = new Set(trace.links[id]);
  const nodes = new Map(trace.nodes.map(n => [n.id, n]));
  return trace.sites.filter(site => site.declaration && links.has(site.id))
    .map(site => ({node: nodes.get(site.id), site}));
}

function results(trace, id) {
  const links = new Set(trace.links[id]);
  const groups = new Map();
  trace.nodes.forEach((node, index) => {
    if (!node.result || !links.has(node.id)) return;
    const {scope, status, environment} = node.result;
    const key = JSON.stringify([node.name, scope, status, environment]);
    if (!groups.has(key)) groups.set(key, {node, index, count: 0});
    groups.get(key).count++;
  });
  return [...groups.values()];
}

function current(trace, files) {
  return Object.entries(trace.sources).every(([file, hash]) => files.has(file) &&
    crypto.createHash('sha256').update(files.get(file)).digest('hex').toUpperCase() === hash);
}
module.exports = {at, definitions, results, current};
