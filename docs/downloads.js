const releases = 'https://api.github.com/repos/Gerson369/jianshudazi/releases';
const installer = /^JianShuDaZi-(?:v\d+\.\d+\.\d+-windows-(?:x64|x86|arm64)\.zip|macOS-universal\.zip|linux-amd64\.deb)$/i;
const cacheKey = 'jianshudazi.desktop-downloads.v1';
const freshFor = 15 * 60 * 1000;

export async function fetchDesktopDownloads(request) {
  let total = 0;
  for (let page = 1; ; page++) {
    const response = await request(`${releases}?per_page=100&page=${page}`, {
      credentials: 'omit', signal: AbortSignal.timeout?.(8000)
    });
    if (!response.ok) throw new Error('Release statistics unavailable');
    const batch = await response.json();
    if (!Array.isArray(batch)) throw new Error('Expected public releases');
    for (const release of batch) {
      if (release.draft || release.prerelease) continue;
      for (const asset of release.assets) {
        if (asset.state !== 'uploaded' || !installer.test(asset.name)) continue;
        if (!Number.isSafeInteger(asset.download_count) || asset.download_count < 0) {
          throw new Error('Invalid download count');
        }
        total += asset.download_count;
      }
    }
    if (batch.length < 100) return total;
  }
}

function validCount(total, at) {
  return Number.isSafeInteger(total) && total >= 0 && Number.isSafeInteger(at) && at > 0;
}

export async function refreshDownloadCount(element) {
  const value = element?.querySelector('[data-download-value]');
  const status = element?.querySelector('[data-download-status]');
  if (!value || !status) return;

  function show(total, at, live) {
    value.textContent = total.toLocaleString('zh-CN');
    const date = new Date(at).toLocaleDateString('zh-CN', {timeZone:'Asia/Shanghai'});
    status.textContent = live ? `更新于 ${date}` : `上次统计 · ${date}`;
  }

  const count = /^\d+$/.test(element.dataset.count) ? Number(element.dataset.count) : NaN;
  const snapshotAt = Date.parse(element.dataset.snapshot);
  let previous = validCount(count, snapshotAt) ? {total:count, at:snapshotAt} : null;
  try {
    const cached = JSON.parse(localStorage.getItem(cacheKey));
    const now = Date.now();
    if (cached && validCount(cached.total, cached.at) && cached.at <= now &&
        (!previous || cached.at >= previous.at)) {
      previous = cached;
      if (now - cached.at < freshFor) {
        show(cached.total, cached.at, false);
        return;
      }
    }
  } catch { /* Storage can be blocked in private browsing. */ }

  if (previous) {
    show(previous.total, previous.at, false);
  } else {
    value.textContent = '—';
    status.textContent = '正在获取统计';
  }
  let total;
  try {
    total = await fetchDesktopDownloads(fetch);
  } catch {
    if (!previous) status.textContent = '统计暂不可用';
    return;
  }
  const at = Date.now();
  show(total, at, true);
  try { localStorage.setItem(cacheKey, JSON.stringify({total, at})); } catch { /* Display works without storage. */ }
}

