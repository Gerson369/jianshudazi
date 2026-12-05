// Build with Node 20+ from a clean checkout. Only modules reachable from scene.js are included.
import { readFile, writeFile, access } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const out = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(out, '../..');
const site = await access(path.join(root, 'docs/scene.js')).then(() => 'docs', () => '网站');
const cache = new Map();

// The renderer uses static relative imports. Inline them as native ES modules so each
// keeps its own scope and file: never needs CORS exceptions or a local HTTP server.
async function inlineModule(file, parents = []) {
  if (cache.has(file)) return cache.get(file);
  if (parents.includes(file)) throw Error('Unexpected module cycle: ' + [...parents, file].join(' -> '));
  let source = await readFile(path.join(root, site, file), 'utf8');
  const imports = [...source.matchAll(/^import\s+[^;]+?\s+from\s+(['"])(\.\/[\w-]+\.js)(?:\?[^'"\s]+)?\1\s*;/gm)];
  for (const item of imports) {
    const url = await inlineModule(item[2].slice(2), [...parents, file]);
    source = source.replace(item[0], item[0].replace(/(['"])(\.\/[^'"]+)\1/, () => JSON.stringify(url)));
  }
  if (/^import\s.*from\s+['"](?!data:)/m.test(source)) throw Error('Unsupported import in ' + file);
  const url = 'data:text/javascript;base64,' + Buffer.from(source).toString('base64');
  cache.set(file, url);
  return url;
}

const assets = {};
for (const file of ['body.webp', 'characters.webp', 'mouse.webp', 'paw.webp', 'box-motion.webp',
  'radio.png', 'camera.png', 'octopus.webp', 'shoulder-hardware.png', 'mechanical-body-parts.png']) {
  const data = await readFile(path.join(root, site, 'art', file));
  assets[file] = 'data:image/' + path.extname(file).slice(1) + ';base64,' + data.toString('base64');
}
const scene = await inlineModule('scene.js');
const template = await readFile(path.join(out, 'stage.template.html'), 'utf8');
const keyboards = await readFile(path.join(root, site, 'keyboard-templates.xml'), 'utf8');
const html = template.replace('SCENE_MODULE', scene).replace('ARTWORK_DATA', JSON.stringify(assets))
  .replace('KEYBOARD_TEMPLATE_XML', () => JSON.stringify(keyboards).replaceAll('<', '\\u003c'));
await writeFile(path.join(out, 'stage.html'), html);
console.log('Built offline ports/web/stage.html (' + cache.size + ' modules)');
