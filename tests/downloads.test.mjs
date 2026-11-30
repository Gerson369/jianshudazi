import assert from 'node:assert/strict';
import test from 'node:test';
import { fetchDesktopDownloads, refreshDownloadCount } from '../docs/downloads.js';

const asset = (name, download_count, state = 'uploaded') => ({name, download_count, state});
const release = (...assets) => ({draft:false, prerelease:false, assets});
const zip = 'JianShuDaZi-v1.2.9-windows-x64.zip';
const ok = data => ({ok:true, json:async () => data});

test('adds Windows, macOS and Linux installers across pages and excludes source, checksums and provisional assets', async () => {
  const pages = [[
    release(asset(zip,23), asset('debug-symbols.zip',800), asset(zip,100,'starter'),
      asset('SHA256SUMS',500),asset('Source code.zip',200),asset('JianShuDaZi-linux-amd64.deb.sha256',100)),
    release(asset('JianShuDaZi-macOS-universal.zip',9),asset('JianShuDaZi-linux-amd64.deb',7)),
    {...release(asset(zip,100)), draft:true}, {...release(asset(zip,100)), prerelease:true},
    ...Array.from({length:96}, () => release())
  ], [release(asset(zip.replace('1.2.9','1.2.8'),44)), release(asset(zip.replace('1.2.9','1.2.7'),3))]];
  const urls = [];
  const total = await fetchDesktopDownloads(async url => {
    urls.push(url);
    return ok(pages[urls.length - 1]);
  });
  assert.equal(total,86);
  assert.deepEqual(urls.map(url => new URL(url).searchParams.get('page')), ['1','2']);
});

test('zero is valid; an unavailable or invalid page must never publish a partial count', async () => {
  assert.equal(await fetchDesktopDownloads(() => ok([release(asset(zip,0))])),0);
  await assert.rejects(fetchDesktopDownloads(() => ok([release(asset(zip,null))])),/Invalid download/);
  let calls = 0;
  await assert.rejects(fetchDesktopDownloads(() => ++calls === 1
    ? ok(Array(100).fill(release(asset(zip,1)))) : {ok:false}),/unavailable/);
});

const makeView = (dataset = {}) => {
  const value = {}, status = {};
  const nodes = {'[data-download-value]':value, '[data-download-status]':status};
  return {value, status, element:{dataset, querySelector:selector => nodes[selector]}};
};

test('live, cached and unavailable results keep the numeric value separate from its status', async t => {
  const at = Date.parse('2026-11-30T14:10:00Z');
  t.mock.method(Date, 'now', () => at);
  let stored = null;
  const descriptor = Object.getOwnPropertyDescriptor(globalThis,'localStorage');
  Object.defineProperty(globalThis,'localStorage',{configurable:true,value:{
    getItem:() => stored, setItem:(_key,data) => { stored = data; }
  }});
  t.after(() => {
    if (descriptor) Object.defineProperty(globalThis,'localStorage',descriptor);
    else delete globalThis.localStorage;
  });

  let reply = ok([release(asset(zip,12345))]);
  const network = t.mock.method(globalThis,'fetch', async () => reply);
  const snapshot = {count:'78', snapshot:'2026-11-29T12:00:00Z'};
  const view = makeView(snapshot);
  const read = () => refreshDownloadCount(view.element);
  await read();
  assert.equal(view.value.textContent,'12,345');
  assert.equal(view.status.textContent,'更新于 2026/11/30');

  reply = {ok:false};
  await read();
  assert.equal(network.mock.callCount(),1);
  assert.equal(view.status.textContent,'上次统计 · 2026/11/30');

  stored = JSON.stringify({total:79, at:at - 16*60000});
  await read();
  assert.equal(network.mock.callCount(),2);
  assert.equal(view.value.textContent,'79');
  assert.match(view.status.textContent,/上次统计/);

  stored = JSON.stringify({total:0, at:at - 3*86400000});
  await read();
  assert.equal(view.value.textContent,'78');
  assert.equal(view.status.textContent,'上次统计 · 2026/11/29');

  stored = null;
  const unknown = makeView({count:'',snapshot:snapshot.snapshot});
  await refreshDownloadCount(unknown.element);
  assert.equal(unknown.value.textContent,'—');
  assert.equal(unknown.status.textContent,'统计暂不可用');
  reply = ok([release(asset(zip,0))]);
  await refreshDownloadCount(unknown.element);
  assert.equal(unknown.value.textContent,'0');
  assert.match(unknown.status.textContent,/更新于/);
});

