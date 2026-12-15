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
// Every bundled package is named with its license. The license text is included where the package ships one.
const packages = new Set();
for (const {metafile} of builds)
  for (const input of Object.keys(metafile.inputs)) {
    const match = /^(?:.*\/)?node_modules\/((?:@[^/]+\/)?[^/]+)\//.exec(input.replace(/^[a-z-]+:/, ''));
    if (match) packages.add(match[1]);
  }
packages.delete('@resvg/resvg-wasm');
const notices = [...packages].sort().map(name => {
  const folder = 'node_modules/' + name + '/';
  const {version, license} = JSON.parse(fs.readFileSync(folder + 'package.json', 'utf8'));
  const file = fs.readdirSync(folder).find(entry => /^licen[cs]e(\.md|\.txt)?$/i.test(entry));
  return name + ' ' + version + ' · ' + (typeof license === 'string' ? license : 'see package') +
    (file ? '\n' + fs.readFileSync(folder + file, 'utf8').trim() : '');
});
fs.writeFileSync('dist/NOTICE.md', notices.join('\n\n') +
  '\n\n@resvg/resvg-wasm 2.6.2 · MPL-2.0 · https://mozilla.org/MPL/2.0/\nSource: https://github.com/thx/resvg-js/tree/v2.6.2\n');
