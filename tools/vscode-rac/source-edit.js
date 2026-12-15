'use strict';
// A relation that a class declares with a marker interface, and the kinds it may join.
const relations = {
  satisfies: {marker: 'ISatisfies', from: ['feature', 'artefact'], to: ['requirement']},
  verifies: {marker: 'IVerifies', from: ['criterion', 'artefact'], to: ['requirement']},
  refines: {marker: 'IRefines', from: ['requirement'], to: ['requirement']},
  derivedFrom: {marker: 'IDerivedFrom', from: ['requirement'], to: ['requirement']},
  requires: {marker: 'IRequires', from: ['feature'], to: ['feature']},
  addresses: {marker: 'IAddresses', from: ['requirement'], to: ['risk']},
  controlledBy: {marker: 'IControlledBy', from: ['feature'], to: ['toggle']},
  whenEnabled: {marker: 'IWhenEnabled', from: ['criterion'], to: ['toggle']},
  whenDisabled: {marker: 'IWhenDisabled', from: ['criterion'], to: ['toggle']}
};

const identifier = /^[A-Za-z_][A-Za-z0-9_]*$/;

// Blank out comments, strings and character literals, keeping every offset.
function code(text) {
  return text.replace(/\/\/[^\n]*|\/\*[\s\S]*?\*\/|@"(?:[^"]|"")*"|"(?:[^"\\\n]|\\.)*"|'(?:[^'\\\n]|\\.)*'/g,
    match => match.replace(/[^\r\n]/g, ' '));
}

// Skip a balanced bracket group that opens at the given offset.
function group(text, at) {
  const pairs = {'<': '>', '(': ')', '[': ']'};
  let depth = 0;
  for (let i = at; i < text.length; i++) {
    if (pairs[text[i]]) depth++;
    else if ('>)]'.includes(text[i]) && --depth === 0) return i + 1;
  }
  return text.length;
}

// Find the class that declares a concept's relations: the class carrying [Id(typeof(Name))], or the class
// with that name. Offsets point into the original text.
function owner(text, name) {
  if (!identifier.test(name)) return;
  const plain = code(text);
  const tagged = new RegExp('\\[\\s*Id\\s*\\(\\s*typeof\\s*\\(\\s*' + name + '\\s*\\)\\s*\\)\\s*\\]' +
    '(?:\\s*\\[[^\\]]*\\])*[\\s\\w]*?\\b(?:class|record)\\s+([A-Za-z_]\\w*)').exec(plain);
  const named = tagged ?? new RegExp('\\b(?:class|record)\\s+(' + name + ')\\b').exec(plain);
  if (!named) return;
  const nameEnd = named.index + named[0].length;
  const nameStart = nameEnd - named[1].length;
  let at = nameEnd;
  const space = () => { while (/\s/.test(plain[at] ?? '')) at++; };
  // The head ends after the name, its type parameters and its primary constructor, before any white space.
  let head = at;
  space();
  if (plain[at] === '<') head = at = group(plain, at);
  space();
  if (plain[at] === '(') head = at = group(plain, at);
  space();
  const entries = [];
  if (plain[at] !== ':') return {name: named[1], nameStart, head, entries};
  let start = ++at;
  const push = end => {
    const raw = plain.slice(start, end);
    if (raw.trim()) entries.push({start: start + raw.length - raw.trimStart().length,
      end: start + raw.trimEnd().length, text: raw.replace(/\s+/g, '')});
  };
  for (; at < plain.length; at++) {
    const char = plain[at];
    if ('<(['.includes(char)) at = group(plain, at) - 1;
    else if (char === ',') { push(at); start = at + 1; }
    else if (char === '{' || char === ';' || /^where\b/.test(plain.slice(at, at + 6)) && /\s/.test(plain[at - 1])) break;
  }
  push(at);
  return {name: named[1], nameStart, head, entries};
}

const entry = (relation, target) => relations[relation].marker + '<' + target + '>';
const matches = (found, relation, target) => found.text === entry(relation, target) ||
  found.text.startsWith(relation && relations[relation].marker + '<') && found.text.endsWith('.' + target + '>');

// Each edit is one replacement {start, end, text}, or undefined when the source does not allow it.
function add(text, name, relation, target) {
  const found = relations[relation] && identifier.test(target) && owner(text, name);
  if (!found || found.entries.some(item => matches(item, relation, target))) return;
  const eol = text.includes('\r\n') ? '\r\n' : '\n';
  if (!found.entries.length) return {start: found.head, end: found.head, text: ' : ' + entry(relation, target)};
  const last = found.entries.at(-1);
  const line = text.lastIndexOf('\n', found.nameStart) + 1;
  const indent = /^\s*/.exec(text.slice(line))[0].replace(/[\r\n]/g, '') + '    ';
  return {start: last.end, end: last.end, text: ',' + eol + indent + entry(relation, target)};
}

function remove(text, name, relation, target) {
  const found = relations[relation] && identifier.test(target) && owner(text, name);
  if (!found) return;
  const index = found.entries.findIndex(item => matches(item, relation, target));
  if (index < 0) return;
  const {entries} = found;
  if (entries.length === 1) return {start: found.head, end: entries[0].end, text: ''};
  return index ? {start: entries[index - 1].end, end: entries[index].end, text: ''}
    : {start: entries[0].start, end: entries[1].start, text: ''};
}

// A new concept is appended to the file that already holds its siblings.
function concept(text, kind, name, statement) {
  if (!identifier.test(name) || new RegExp('\\b(?:class|record)\\s+' + name + '\\b').test(code(text))) return;
  const eol = text.includes('\r\n') ? '\r\n' : '\n';
  const quoted = JSON.stringify(String(statement).replace(/[\r\n]+/g, ' '));
  const body = kind === 'requirement' ? [
    'public sealed class ' + name + ' : FunctionalRequirement', '{',
    '    public override string Statement => ' + quoted + ';', '',
    '    public override Intent Intent => new(Why: "State why this requirement exists.");', '}']
    : kind === 'feature' ? ['public sealed class ' + name + ' : Feature', '{',
      '    public override string Title => ' + quoted + ';', '}'] : undefined;
  if (!body) return;
  const end = text.trimEnd().length;
  return {start: end, end: text.length, text: eol + eol + body.join(eol) + eol};
}

const apply = (text, edit) => text.slice(0, edit.start) + edit.text + text.slice(edit.end);
module.exports = {relations, identifier, owner, add, remove, concept, apply};
