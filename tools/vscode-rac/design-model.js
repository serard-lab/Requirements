'use strict';
// The design path in the editor, without VS Code: what rac design serve answers, turned into what the editor shows.
// node --test runs these functions; design.js gives them to VS Code.

// Whether a YAML text is the manifest of a system workspace, such as models/plans.yaml: it gives a schema and a system.
function isManifest(text) {
  return /^schema:\s*\d+\s*$/m.test(text) && /^system:\s*\S+/m.test(text);
}

// The ID that a line of code or of a test names at a character, such as SAGA:OP-HANDLE or SAGA:AC-RETRY-001: what leads
// back from the code to the system.
function idAt(line, character) {
  for (const match of line.matchAll(/[A-Z][A-Z0-9]*:[A-Z][A-Z0-9]*(?:-[A-Z0-9]+)*/g))
    if (character >= match.index && character <= match.index + match[0].length) return match[0];
}

// The places of a requirement's trace, in the order of the path from the system to the tests. Only those that have a
// location: a design element that was not derived to disk yet has none.
function traceItems(trace) {
  const items = [];
  const add = (group, label, description, location) => { if (location) items.push({group, label, description, location}); };
  const local = target => target.slice(target.indexOf('#') + 1);
  const {requirement} = trace;
  add('requirement', requirement.name ?? requirement.id, requirement.id + (requirement.text ? ' · ' + requirement.text : ''), requirement.location);
  for (const satisfier of trace.satisfiedBy) add('system', satisfier.name ?? satisfier.id, 'satisfies it · ' + satisfier.keyword, satisfier.location);
  for (const realization of trace.realizations)
    add('design', local(realization.target), 'realizes it in plan ' + realization.plan + (realization.operation ? ' · ' + realization.operation : ''), realization.location);
  for (const verification of trace.verifications) {
    add('system', verification.name ?? verification.id, 'verifies it · ' + verification.id + ' · ' + verification.verdict, verification.location);
    for (const interaction of verification.interactions) add('design', local(interaction.target), 'scenario of ' + verification.id, interaction.location);
  }
  for (const hit of trace.code) add('code', hit.file, hit.id + ' · ' + hit.text, hit.location);
  for (const hit of trace.tests) add('tests', hit.file, hit.id + ' · ' + hit.text, hit.location);
  return items;
}

// A scenario as numbered lines: who sends what to whom.
function scenarioLines(verification) {
  return (verification.scenario ?? []).map((message, index) =>
    (index + 1) + '. ' + (message.from ?? '?') + ' sends ' + (message.name ?? message.id) +
    (message.payload ? ' (' + message.payload.split('::').pop() + ')' : '') + ' to ' + (message.to ?? '?'));
}

// What a rename proposal tells before it is applied: how many places in how many files, and what it changes in the designs.
function proposalDetail(proposal, shown = 12) {
  const files = Object.values(proposal.edit.changes);
  const places = files.reduce((count, edits) => count + edits.length, 0);
  const lines = [places + (places === 1 ? ' place' : ' places') + ' in ' + files.length + (files.length === 1 ? ' file.' : ' files.')];
  if (proposal.changes.length) {
    lines.push('', 'The designs change:');
    lines.push(...proposal.changes.slice(0, shown).map(change => '· ' + change));
    if (proposal.changes.length > shown) lines.push('· and ' + (proposal.changes.length - shown) + ' more');
  }
  if (proposal.diagnostics.length) lines.push('', 'The designs would be blocked:', ...proposal.diagnostics.map(diagnostic => '· ' + diagnostic));
  return lines.join('\n');
}

const escape = text => String(text).replace(/[&<>"']/g, letter => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'})[letter]);

// The page of the views: a contents list, then each view as the SVG that was rendered for it, or as its Mermaid text when
// it could not be. It runs no script.
function viewsHtml(state, svgs, cspSource) {
  const order = {components: 0, classes: 1, states: 2, sequence: 3};
  const views = [...state.views].sort((a, b) => (order[a.kind] ?? 9) - (order[b.kind] ?? 9) || a.name.localeCompare(b.name));
  const anchor = view => 'view-' + view.name.replace(/[^\w-]/g, '-');
  const errors = state.diagnostics.filter(diagnostic => diagnostic.severity === 'error');
  const banner = state.stale
    ? '<p class="stale">' + escape(state.message ?? 'These views are stale.') + '</p>' + (errors.length
      ? '<ul class="errors">' + errors.map(diagnostic => '<li>' + escape(diagnostic.code + ': ' + diagnostic.message) + '</li>').join('') + '</ul>' : '')
    : '';
  return '<!DOCTYPE html><html><head><meta charset="utf-8">' +
    '<meta http-equiv="Content-Security-Policy" content="default-src \'none\'; style-src \'unsafe-inline\' ' + cspSource + '; img-src data:;">' +
    '<style>body{font-family:var(--vscode-font-family);color:var(--vscode-foreground);} nav a{margin-right:1em;} ' +
    'section{margin:1.5em 0;} section svg{max-width:100%;height:auto;background:#101925;border-radius:4px;} ' +
    '.stale{color:var(--vscode-editorWarning-foreground);} .errors{color:var(--vscode-errorForeground);} pre{white-space:pre-wrap;}</style>' +
    '</head><body><h1>Designs · v' + state.version + '</h1>' + banner +
    '<nav>' + views.map(view => '<a href="#' + anchor(view) + '">' + escape(view.name) + '</a>').join('') + '</nav>' +
    views.map(view => '<section id="' + anchor(view) + '"><h2>' + escape(view.name) + ' <small>' + escape(view.kind) + '</small></h2>' +
      (svgs.get(view.name) ?? '<pre>' + escape(view.text) + '</pre>') + '</section>').join('') +
    '</body></html>';
}

// The URIs of a workspace that the rac container mounts at /work, as rac design serve --target rac reads and writes them:
// toServer maps a URI of the editor under the workspace to /work, and fromServer maps it back. A drive letter is matched
// as VS Code writes it, c%3A, or as rac writes it, C:.
const mount = 'file:///work';
function mountedUris(workspaceUri) {
  const drive = value => value.replace(/^file:\/\/\/([a-z])(?:%3A|:)/i, (_, letter) => 'file:///' + letter.toLowerCase() + '%3A');
  const host = drive(workspaceUri.replace(/\/$/, ''));
  const under = (value, prefix, caseless) => {
    const [head, tail] = [value.slice(0, prefix.length), value.slice(prefix.length)];
    return (caseless ? head.toLowerCase() === prefix.toLowerCase() : head === prefix) && (tail === '' || tail.startsWith('/'));
  };
  return {
    toServer: value => {
      if (!value.startsWith('file:///')) return value;
      const written = drive(value);
      return under(written, host, process.platform === 'win32') ? mount + written.slice(host.length) : value;
    },
    fromServer: value => under(value, mount, false) ? host + value.slice(mount.length) : value
  };
}

// A JSON value with every string, values and keys, mapped: the URIs of a message, wherever it carries them.
function mapStrings(value, map) {
  if (typeof value === 'string') return map(value);
  if (Array.isArray(value)) return value.map(each => mapStrings(each, map));
  if (value && typeof value === 'object') return Object.fromEntries(Object.entries(value).map(([key, each]) => [map(key), mapStrings(each, map)]));
  return value;
}

module.exports = {isManifest, idAt, traceItems, scenarioLines, proposalDetail, viewsHtml, mountedUris, mapStrings};
