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

test('shows only the latest complete GitHub result, including zero', async t => {
  const value = {textContent:'78'}, status = {};
  const nodes = {'[data-download-value]':value, '[data-download-status]':status};
  const view = {querySelector:selector => nodes[selector]};
  const replies = [ok([release(asset(zip,12345))]), {ok:false}, ok([release(asset(zip,0))])];
  t.mock.method(globalThis, 'fetch', async (_url, options) => {
    assert.equal(options.cache,'no-store');
    return replies.shift();
  });

  for (const [expected, label] of [['12,345','已获取最新统计'], ['—','统计暂不可用'], ['0','已获取最新统计']]) {
    const loading = refreshDownloadCount(view);
    assert.equal(value.textContent,'—');
    assert.equal(status.textContent,'正在查询 GitHub');
    await loading;
    assert.equal(value.textContent,expected);
    assert.equal(status.textContent,label);
  }
});
