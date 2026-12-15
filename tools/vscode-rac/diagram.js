'use strict';
const clean = value => String(value).replace(/[^a-zA-Z0-9 ._-]/g, ' ').trim().slice(0, 60);

function label(node) {
  const local = node.id.split(':').at(-1);
  if (node.result) return node.result.scope + ' ' + node.result.status;
  if (node.kind === 'requirement' || node.kind === 'criterion') return local;
  if (node.kind === 'feature') return local.slice(5).replaceAll('-', ' ');
  return node.name;
}

const ratio = (name, passed, total) =>
  !Number.isSafeInteger(passed) || !Number.isSafeInteger(total) || total <= 0 || passed < 0 || passed > total
    ? name + ' not run'
    : name + ' ' + passed + '/' + total + ' (' + Number((100 * passed / total).toFixed(1)) + '%)';

// Collapse sorted line numbers into ranges such as 43-44, 46.
function ranges(lines) {
  if (!Array.isArray(lines) || !lines.every(n => Number.isSafeInteger(n) && n > 0)) return [];
  const spans = [];
  for (const line of lines) {
    if (spans.length && line === spans.at(-1)[1] + 1) spans.at(-1)[1] = line;
    else spans.push([line, line]);
  }
  return spans.map(([first, last]) => first === last ? String(first) : first + '-' + last);
}

const capped = (items, limit) => items.length > limit
  ? [...items.slice(0, limit), 'plus ' + (items.length - limit) + ' more'] : items;

// Everything measured for one scored run. The trace is local data, so names are cleaned like any label.
function scoreLines(scores) {
  if (!scores) return [];
  const {seed, fuzz, property, coverage, killed, survived} = scores;
  const lines = Number.isSafeInteger(seed) ? ['Seed ' + seed] : [];
  lines.push(ratio('Fuzz', fuzz.passed, fuzz.total), ratio('Property', property.passed, property.total),
    ratio('Coverage', coverage?.covered, coverage?.total));
  const missed = ranges(coverage?.missed);
  if (missed.length)
    lines.push('Missed ' + clean(String(coverage.file).split('/').at(-1)) + ' ' + capped(missed, 6).join(', '));
  lines.push(ratio('Mutation', killed.length, killed.length + survived.length));
  if (survived.length) lines.push('Survived', ...capped(survived.map(clean), 8));
  return lines;
}

const worst = results => !results.length ? undefined
  : results.some(r => !['passed', 'pending'].includes(r.status)) ? 'failed'
  : results.some(r => r.status === 'pending') ? 'pending' : 'passed';

const paint = status => (status === 'passed' ? 'fill:#103e34,stroke:#57d699'
  : status === 'pending' ? 'fill:#493514,stroke:#f6bf55' : 'fill:#521f30,stroke:#ff8697') + ',color:#ffffff';

// A test box carries its own runs, grouped by outcome and context, then the scores of its scored run.
function testBox(trace, nodes, id) {
  const results = trace.edges.filter(e => e.to === id && e.relation === 'resultOf')
    .map(e => nodes.get(e.from)?.result).filter(Boolean);
  const counts = new Map();
  for (const {status, scope, environment} of results) {
    const run = clean(String(status).toUpperCase() + ' ' + scope + ' ' + environment);
    counts.set(run, (counts.get(run) || 0) + 1);
  }
  const runs = [...counts].map(([run, count]) => count === 1 ? run : run + ' x' + count);
  return {status: worst(results),
    lines: [...capped(runs, 4), ...scoreLines(results.find(r => r.scores)?.scores)]};
}

function diagram(trace, id) {
  const nodes = new Map(trace.nodes.map(n => [n.id, n]));
  const focus = nodes.get(id);
  const groups = new Map();
  for (const edge of trace.edges) {
    if (edge.from !== id && edge.to !== id) continue;
    if (edge.relation === 'contains' && focus.kind !== 'spec') continue;
    const incoming = edge.to === id;
    if (incoming && edge.relation === 'resultOf' && focus.kind === 'test') continue;
    const peer = nodes.get(incoming ? edge.from : edge.to);
    const key = [incoming, edge.relation, peer.kind].join('/');
    if (!groups.has(key)) groups.set(key, {incoming, relation: edge.relation, kind: peer.kind, labels: new Map()});
    const counts = groups.get(key).labels;
    const name = clean(label(peer));
    counts.set(name, (counts.get(name) || 0) + 1);
  }
  const own = focus.kind === 'test' ? testBox(trace, nodes, id).lines : [];
  const title = [clean(focus.kind.toUpperCase()), clean(label(focus)), ...own];
  const lines = ['flowchart LR', '  N0["' + title.join('<br/>') + '"]'];
  let i = 0;
  for (const {incoming, relation, kind, labels} of groups.values()) {
    const key = 'N' + (++i);
    const names = [...labels].map(([name, count]) => count === 1 ? name : name + ' x' + count);
    lines.push('  ' + key + '["' + clean(kind.toUpperCase()) + '<br/>' + capped(names, 4).join('<br/>') + '"]');
    lines.push('  ' + (incoming ? key : 'N0') + ' -->|' + clean(relation) + '| ' + (incoming ? 'N0' : key));
  }
  lines.push('  style N0 fill:#174d57,stroke:#5eead4,color:#ffffff');
  return lines.join('\n');
}
// Follow only direct verification paths. A dependent feature's results belong to that feature.
function verification(trace, id) {
  const criteria = new Set([id]);
  const tests = new Set([id]);
  const edges = [];
  for (const edge of trace.edges) {
    if (edge.to === id && ['belongsTo','verifies'].includes(edge.relation)) criteria.add(edge.from);
    if (edge.to === id && edge.relation === 'calls') tests.add(edge.from);
  }
  for (const edge of trace.edges) {
    if (edge.relation === 'checks' && criteria.has(edge.to)) {
      tests.add(edge.from);
      edges.push(edge);
    }
  }
  const results = new Set([id]);
  for (const edge of trace.edges) {
    if (edge.relation === 'resultOf' && tests.has(edge.to)) {
      results.add(edge.from);
      edges.push(edge);
    }
  }
  const evidence = trace.nodes.filter(n => n.result && results.has(n.id));
  const counts = new Map();
  for (const {result} of evidence)
    counts.set(result.status, (counts.get(result.status) || 0) + 1);
  const summary = [...counts].map(([status,count]) => count + ' ' + clean(status)).join(' · ');
  return {edges, summary, evidence};
}

// The explored neighbourhood as data: the selected concept, its direct relations and its verification path.
// A run is folded into its test box. It keeps a node of its own only when it is the selected concept.
// A specification contains its concepts, so its view nests them instead of drawing one edge to each.
function view(trace, id, extra = []) {
  const nodes = new Map(trace.nodes.map(n => [n.id, n]));
  const focus = nodes.get(id);
  if (!focus) return;
  const proof = verification(trace, id);
  const all = [...new Set([...trace.edges.filter(e => e.from === id || e.to === id), ...proof.edges])];
  const folded = new Set(all.filter(e => e.relation === 'resultOf' && e.from !== id).map(e => e.from));
  const nested = new Set(focus.kind === 'spec'
    ? all.filter(e => e.from === id && e.relation === 'contains').map(e => e.to) : []);
  const edges = all.filter(e => !folded.has(e.from) && !(e.from === id && nested.has(e.to)));
  const ids = [...new Set([id, ...all.flatMap(e => [e.from, e.to]), ...extra])]
    .filter(key => !folded.has(key) && nodes.has(key));
  const drawn = ids.map(key => {
    const node = nodes.get(key);
    const site = trace.sites.find(s => s.id === key && s.declaration);
    const {result} = node;
    let rows = [], status = result?.status;
    if (node.kind === 'test') {
      if (site) rows.push(clean(site.file.split('/').at(-1)) + ':' + (site.line + 1));
      const box = testBox(trace, nodes, key);
      rows.push(...box.lines);
      status = box.status;
    }
    return {id: key, kind: node.kind, name: node.name, rows, status,
      label: clean(key.split(':').slice(1).join(':') || key),
      title: result ? clean([result.status.toUpperCase(), result.scope, result.environment, ...result.arguments].join(' '))
        : node.name,
      parent: nested.has(key) ? id : undefined,
      site: site && {file: site.file, line: site.line, column: site.column, length: site.length}};
  });
  return {focus: id, nodes: drawn, edges, summary: proof.summary};
}
// A specification can also be drawn as a relation map (one box per kind) or as traceability lanes (one box per
// concept, every link drawn). Such a view is named mode@spec, with an optional relation@from@to filter or @@kind.
const views = ['map', 'lanes'];
function parseView(focus) {
  const [mode, spec, relation, from, to] = String(focus ?? '').split('@');
  if (!views.includes(mode) || !spec) return;
  return {mode, spec, relation: relation || undefined, from: from || undefined, to: to || undefined};
}
const viewId = (mode, spec, relation = '', from = '', to = '') =>
  [mode, spec, relation, from, to].join('@').replace(/@+$/, '');
const specOf = focus => parseView(focus)?.spec ?? String(focus ?? '').split(':')[0];

// The concepts a specification contains, by id.
function members(trace, spec) {
  const ids = new Set(trace.edges.filter(e => e.from === spec && e.relation === 'contains').map(e => e.to));
  return new Map(trace.nodes.filter(n => ids.has(n.id)).map(n => [n.id, n]));
}

// The links between the concepts of a specification, without duplicates and without containment.
function links(trace, inside) {
  const seen = new Set();
  return trace.edges.filter(e => {
    const key = JSON.stringify([e.from, e.relation, e.to]);
    if (e.relation === 'contains' || !inside.has(e.from) || !inside.has(e.to) || seen.has(key)) return false;
    seen.add(key);
    return true;
  });
}

// The multiplicity observed over a list of counts: 1, 0..2, 3.
function multiplicity(counts) {
  if (!counts.length) return '0';
  const min = Math.min(...counts), max = Math.max(...counts);
  return min === max ? String(min) : min + '..' + max;
}

// One box per kind, one edge per relation between two kinds. An edge carries its number of links and, at each
// end, how many concepts of that end one concept of the other end is linked to.
function relationMap(trace, spec) {
  if (!trace.nodes.some(n => n.id === spec)) return;
  const inside = members(trace, spec);
  const byKind = new Map();
  for (const node of inside.values()) byKind.set(node.kind, [...(byKind.get(node.kind) ?? []), node.id]);
  const groups = new Map();
  for (const edge of links(trace, inside)) {
    const from = inside.get(edge.from).kind, to = inside.get(edge.to).kind;
    const key = [from, edge.relation, to].join('/');
    if (!groups.has(key)) groups.set(key, {from, relation: edge.relation, to, edges: []});
    groups.get(key).edges.push(edge);
  }
  const map = [...groups.values()].map(({from, relation, to, edges}) => {
    const tally = (ids, end) => ids.map(id => edges.filter(e => e[end] === id).length);
    return {from, relation, to, count: edges.length, view: viewId('lanes', spec, relation, from, to),
      // How many targets one source has, drawn at the target end, and how many sources one target has.
      perSource: multiplicity(tally(byKind.get(from), 'from')), perTarget: multiplicity(tally(byKind.get(to), 'to'))};
  });
  return {spec, kinds: [...byKind].map(([kind, ids]) => ({kind, count: ids.length, view: viewId('lanes', spec, '', kind)})),
    links: map};
}

// The relations that tell how a requirement is verified and satisfied, when the lanes are not filtered.
const traced = ['checks', 'verifies', 'satisfies', 'addresses', 'refines', 'derivedFrom'];

// Every concept of the chosen kinds and every chosen link, with its link counts per relation as rows.
// A count of zero marks a concept that misses a link its kind has elsewhere.
function lanes(trace, focus) {
  const chosen = parseView(focus);
  if (chosen?.mode !== 'lanes' || !trace.nodes.some(n => n.id === chosen.spec)) return;
  const inside = members(trace, chosen.spec);
  const kindOf = id => inside.get(id).kind;
  const all = links(trace, inside);
  const edges = chosen.relation
    ? all.filter(e => e.relation === chosen.relation && (!chosen.from || kindOf(e.from) === chosen.from) &&
      (!chosen.to || kindOf(e.to) === chosen.to))
    : chosen.from ? all.filter(e => kindOf(e.from) === chosen.from || kindOf(e.to) === chosen.from)
    : all.filter(e => traced.includes(e.relation));
  // A row per relation and direction a kind takes part in, such as "← verifies 2" for a requirement.
  const ends = new Map();
  for (const e of edges) {
    const out = kindOf(e.from) + '/' + e.relation + '/out', back = kindOf(e.to) + '/' + e.relation + '/in';
    ends.set(out, [...(ends.get(out) ?? []), e.from]);
    ends.set(back, [...(ends.get(back) ?? []), e.to]);
  }
  const kinds = new Set(chosen.relation ? [chosen.from, chosen.to].filter(Boolean) : chosen.from ? [chosen.from] : []);
  for (const key of ends.keys()) kinds.add(key.split('/')[0]);
  const nodes = new Map(trace.nodes.map(n => [n.id, n]));
  // Every concept of a drawn kind is shown, so a concept without links stands out.
  const drawn = [...inside.values()].filter(n => kinds.has(n.kind)).map(node => {
    const rows = [];
    let unlinked = false;
    const peers = [...inside.values()].filter(other => other.kind === node.kind).length;
    for (const [key, ids] of ends) {
      const [kind, relation, direction] = key.split('/');
      if (kind !== node.kind) continue;
      const n = ids.filter(id => id === node.id).length;
      // A missing link is worth showing when most concepts of the kind have one.
      const expected = new Set(ids).size * 2 > peers;
      if (!n && !expected) continue;
      rows.push(direction === 'out' ? relation + ' → ' + n : '← ' + relation + ' ' + n);
      unlinked ||= !n;
    }
    const site = trace.sites.find(s => s.id === node.id && s.declaration);
    const status = node.kind === 'test' ? testBox(trace, nodes, node.id).status : undefined;
    return {id: node.id, kind: node.kind, name: node.name, title: node.name, rows, status, unlinked,
      label: clean(node.id.split(':').slice(1).join(':') || node.id),
      site: site && {file: site.file, line: site.line, column: site.column, length: site.length}};
  });
  // Sources first, so that the layout reads from tests to requirements.
  const order = ['test', 'criterion', 'feature', 'artefact', 'requirement', 'risk', 'toggle'];
  const rank = kind => (order.indexOf(kind) + order.length + 1) % (order.length + 1);
  drawn.sort((a, b) => rank(a.kind) - rank(b.kind) || a.id.localeCompare(b.id));
  const shown = new Set(drawn.map(n => n.id));
  return {focus, spec: chosen.spec, nodes: drawn, edges: edges.filter(e => shown.has(e.from) && shown.has(e.to))};
}

module.exports = {diagram, view, verification, scoreLines, parseView, viewId, specOf, relationMap, lanes, multiplicity};
