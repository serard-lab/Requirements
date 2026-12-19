'use strict';
const crypto = require('node:crypto');

function at(trace, file, line, column) {
  return trace.sites.find(s => s.file === file && s.line === line &&
    column >= s.column && column < s.column + s.length)?.id;
}

// The PHP projection that owns a workspace file: its root folder, and the file relative to that root.
// Only package sources and acceptance tests declare concepts.
function phpProject(file) {
  const match = /^(.+?)\/(packages\/[^/]+\/src\/.+\.php|tests\/Acceptance\/[^/]+\.php)$/.exec(file);
  if (match) return {root: match[1], file: match[2]};
}

// PHP projections share the specification's IDs, but Roslyn only records C# spans.
// Resolve a declaration from the open buffer and the scaffold that owns this file.
function phpAt(trace, scaffold, file, lines, line) {
  const component = scaffold?.component;
  if (typeof component !== 'string' || typeof scaffold.profile !== 'string' || !scaffold.profile.startsWith('php/')) return;
  const type = /^\s*(?:(?:abstract|final|readonly)\s+)*(?:class|interface|enum)\s+(\w+)\b/.exec(lines[line]);
  const declaresType = type && file.endsWith('/' + type[1] + '.php');
  const method = /^\s*(?:(?:public|protected|private|static|abstract|final)\s+)*function\s+(\w+)\s*\(/.exec(lines[line]);
  if (file.startsWith('tests/')) {
    const criterion = scaffold.sources?.[file];
    if ((declaresType || method?.[1] === 'check') && typeof criterion === 'string' && criterion.startsWith(component + ':'))
      return trace.nodes.find(n => n.kind === 'criterion' && n.id === criterion)?.id;
    return;
  }
  if (declaresType)
    return trace.nodes.find(n => n.kind === 'product' && n.id === component + ':PRODUCT' && n.name === type[1])?.id;
  if (!method) return;

  // Only the method's own PHPDoc can supply its operation ID. Attributes can follow the block.
  let i = line - 1;
  while (i >= 0 && (!lines[i].trim() || /^\s*#\[.*\]\s*$/.test(lines[i]))) i--;
  if (lines[i]?.trim() !== '*/') return;
  while (i > 0 && /^\s*\*/.test(lines[i - 1])) i--;
  if (lines[i - 1]?.trim() !== '/**') return;
  const id = lines[i].trim().slice(1).trim();
  if (id.startsWith(component + ':OP-'))
    return trace.nodes.find(n => n.kind === 'operation' && n.id === id)?.id;
}

// The concept that a line of a PHP file declares, with the scaffold of the projection that owns the file.
// read(path) gives the text of a workspace file. IDs come from the text, so a stale trace still resolves them.
async function phpLocate(trace, file, lines, line, read) {
  const project = phpProject(file);
  if (!project) return;
  let scaffold;
  try {
    scaffold = JSON.parse(await read(project.root + '/.rac-scaffold.json'));
  } catch { return; }
  return phpAt(trace, scaffold, project.file, lines, line);
}

// Where a PHP projection declares a concept: the inverse of phpAt over the projection's files, by relative path.
// The site spans the declared name, which keeps PHP's case, such as add for the operation Add.
function phpSite(trace, scaffold, id, files) {
  for (const file of [...files.keys()].sort()) {
    const lines = files.get(file);
    for (let line = 0; line < lines.length; line++) {
      if (phpAt(trace, scaffold, file, lines, line) !== id) continue;
      const name = /\b(?:class|interface|enum|function)\s+(\w+)/.exec(lines[line]);
      if (name) return {file, line, column: name.index + name[0].length - name[1].length, length: name[1].length};
    }
  }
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
module.exports = {at, phpProject, phpAt, phpLocate, phpSite, definitions, results, current};
