import assert from 'node:assert/strict';
import test from 'node:test';
import { fetchWindowsDownloads } from '../docs/downloads.js';

const asset = (name, download_count, state = 'uploaded') => ({name, download_count, state});
const release = (...assets) => ({draft:false, prerelease:false, assets});
const zip = 'JianShuDaZi-v1.2.9-windows-x64.zip';
const ok = data => ({ok:true, json:async () => data});

test('adds portable Windows assets from all pages and excludes other files and provisional releases', async () => {
  const pages = [[
    release(asset(zip,23), asset('debug-symbols.zip',800), asset(zip,100,'starter')),
    {...release(asset(zip,100)), draft:true}, {...release(asset(zip,100)), prerelease:true},
    ...Array.from({length:97}, () => release())
  ], [release(asset(zip.replace('1.2.9','1.2.8'),44)), release(asset(zip.replace('1.2.9','1.2.7'),3))]];
  const urls = [];
  const total = await fetchWindowsDownloads(async url => {
    urls.push(url);
    return ok(pages[urls.length - 1]);
  });
  assert.equal(total,70);
  assert.deepEqual(urls.map(url => new URL(url).searchParams.get('page')), ['1','2']);
});

test('zero is valid; an unavailable or invalid page must never publish a partial count', async () => {
  assert.equal(await fetchWindowsDownloads(() => ok([release(asset(zip,0))])),0);
  await assert.rejects(fetchWindowsDownloads(() => ok([release(asset(zip,null))])),/Invalid download/);
  let calls = 0;
  await assert.rejects(fetchWindowsDownloads(() => ++calls === 1
    ? ok(Array(100).fill(release(asset(zip,1)))) : {ok:false}),/unavailable/);
});
