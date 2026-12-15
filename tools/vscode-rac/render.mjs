import {renderMermaidSVG} from 'beautiful-mermaid';
import {Resvg, initWasm} from '@resvg/resvg-wasm';
import fs from 'node:fs';
import path from 'node:path';

const colors = {bg:'#101925', _line:'#81a7bd', _arrow:'#94c8df', '_node-fill':'#1c2b40',
  '_node-stroke':'#456483', _text:'#e6edf7', '_text-sec':'#a6edf0', '_inner-stroke':'#233c52'};
let ready;
let fonts;

export async function render(source) {
  ready ??= initWasm(fs.readFileSync(path.join(__dirname, 'index_bg.wasm')));
  await ready;
  fonts ??= [path.join(process.env.SystemRoot || 'C:/Windows', 'Fonts/segoeui.ttf'),
    '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', '/System/Library/Fonts/Supplemental/Arial.ttf']
    .filter(p => fs.existsSync(p)).map(p => fs.readFileSync(p));
  if (!fonts.length) throw Error('A local TrueType font is required.');
  const svg = vector(source);
  const renderer = new Resvg(svg, {background:colors.bg, fitTo:{mode:'zoom',value:1.75},
    font:{fontBuffers:fonts, loadSystemFonts:false, defaultFontFamily:'Segoe UI'}});
  try {
    const img = renderer.render();
    try {
      return {data: Buffer.from(img.asPng()), width: Math.min(570, Math.ceil(img.width / 1.75))};
    } finally { img.free(); }
  } finally { renderer.free(); }
}


export function vector(source) {
  // Resolve CSS variables for resvg and remove the browser font import. No network access.
  return renderMermaidSVG(source, {font:'Segoe UI', padding:14, nodeSpacing:12, layerSpacing:28})
    .replace(/<style>[\s\S]*?<\/style>/g, '')
    .replace(/var\(--([\w-]+)\)/g, (_, key) => colors[key] || colors._text)
    .replace(/<text /g, '<text font-family="Segoe UI" ');
}
