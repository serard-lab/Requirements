const fs = require('node:fs');
const {execFileSync} = require('node:child_process');
const esbuild = require('esbuild');
process.chdir(__dirname);
fs.mkdirSync('dist', {recursive:true});
execFileSync('dotnet', ['build', 'ShiftState', '-f', 'net10.0', '-c', 'Release', '--nologo'], {stdio:'inherit'});
for (const suffix of ['dll', 'runtimeconfig.json', 'deps.json']) {
  fs.copyFileSync('ShiftState/bin/Release/net10.0/ShiftState.' + suffix, 'dist/ShiftState.' + suffix);
}
fs.copyFileSync(require.resolve('@resvg/resvg-wasm/index_bg.wasm'), 'dist/index_bg.wasm');
const builds = [esbuild.buildSync({absWorkingDir:__dirname, entryPoints:['render.mjs'], bundle:true, platform:'node', format:'cjs',
  target:'node20', minify:true, metafile:true, outfile:'dist/render.cjs'})];
// The diagram editor: the GLSP server and its VS Code glue for the extension host, and the client for the webview.
const glsp = {absWorkingDir:__dirname, bundle:true, minify:true, metafile:true, tsconfig:'glsp/tsconfig.json', logLevel:'warning'};
builds.push(esbuild.buildSync({...glsp, entryPoints:['glsp/host.ts'], platform:'node', format:'cjs', target:'node20',
  external:['vscode'], outfile:'dist/glsp-host.cjs'}));
builds.push(esbuild.buildSync({...glsp, entryPoints:['glsp/webview.ts'], platform:'browser', format:'iife', target:'es2022',
  loader:{'.ttf':'dataurl'}, outfile:'dist/glsp-webview.js'}));
// Every bundled package is named with its license, source and license texts. A license that nobody has reviewed stops the build.
// BlueOak-1.0.0 (minimatch, through vscode-languageclient) is permissive: it asks, as MIT does, that its notice stays
// with the code.
const reviewed = new Set(['MIT', 'ISC', 'BSD-2-Clause', 'Apache-2.0', 'BlueOak-1.0.0', 'CC-BY-4.0', 'MPL-2.0', 'EPL-2.0',
  '(EPL-2.0 OR GPL-2.0 WITH Classpath-exception-2.0)']);
const folders = new Set();
for (const {metafile} of builds)
  for (const input of Object.keys(metafile.inputs)) {
    const match = /^(?:.*\/)?node_modules\/(?:@[^/]+\/)?[^/]+\//.exec(input.replace(/^[a-z-]+:/, ''));
    if (match) folders.add(match[0]);
  }
const notices = [...folders].map(folder => {
  const {name, version, license, repository} = JSON.parse(fs.readFileSync(folder + 'package.json', 'utf8'));
  if (!reviewed.has(license)) throw new Error(name + ' ' + version + ' has a license that is not reviewed: ' + JSON.stringify(license));
  const path = /^(?:.*github\.com[/:]|github:)?([^/:]+\/[^/]+?)(?:\.git)?$/.exec(repository?.url ?? repository ?? '')?.[1];
  if (!path) throw new Error(name + ' ' + version + ' names no GitHub repository');
  // EPL and MPL require a way to get the source of this exact version.
  const tag = /EPL|MPL/.test(license) ? '/tree/' + (name === 'elkjs' ? '' : 'v') + version : '';
  const texts = fs.readdirSync(folder).filter(entry => /^(licen[cs]e|copying|notice|copyrightnotice|thirdpartynotices?)([-.].*)?$/i.test(entry))
    .map(entry => fs.readFileSync(folder + entry, 'utf8').trim());
  // Some packages state their license only in the README, whose name differs in case, such as readme.md: Linux tells
  // them apart.
  const readme = fs.readdirSync(folder).find(entry => /^readme\.md$/i.test(entry));
  if (!texts.length && readme) texts.push(/^## License\s[\s\S]*/m.exec(fs.readFileSync(folder + readme, 'utf8'))?.[0].trim());
  if (!texts[0]) throw new Error(name + ' ' + version + ' ships no license text');
  return name + ' ' + version + ' · ' + license + '\nSource: https://github.com/' + path + tag + '\n\n' + texts.join('\n\n');
});
fs.writeFileSync('dist/NOTICE.md', 'RaC Links is licensed under the MIT License. It bundles the packages below, each under its own license.\n' +
  'Packages offered under EPL-2.0 or GPL-2.0 are used under EPL-2.0.\n\n' + notices.sort().join('\n\n') + '\n');
