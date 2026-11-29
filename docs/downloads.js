const releases = 'https://api.github.com/repos/Gerson369/jianshudazi/releases';
const portableZip = /^JianShuDaZi-v[\d.]+-windows-(?:x64|x86|arm64)\.zip$/i;
const cacheKey = 'jianshudazi.windows-downloads.v1';
const freshFor = 15 * 60 * 1000;

export async function fetchWindowsDownloads(request) {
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
        if (asset.state !== 'uploaded' || !portableZip.test(asset.name)) continue;
        if (!Number.isSafeInteger(asset.download_count) || asset.download_count < 0) {
          throw new Error('Invalid download count');
        }
        total += asset.download_count;
      }
    }
    if (batch.length < 100) return total;
  }
}

function showCount(element, total, at, stale) {
  const day = new Date(at).toLocaleDateString('zh-CN');
  element.textContent = `累计下载 ${total.toLocaleString('zh-CN')} 次${stale ? '（上次统计）' : ''}`;
  element.title = `GitHub 各正式版 Windows 免安装包下载次数 · ${day} 统计`;
}

export async function refreshDownloadCount(element) {
  try {
    const cached = JSON.parse(localStorage.getItem(cacheKey));
    const now = Date.now();
    if (cached && Number.isSafeInteger(cached.total) && cached.total >= 0 &&
        Number.isSafeInteger(cached.at) && cached.at >= Date.parse(element.dataset.snapshot) && cached.at <= now) {
      const stale = now - cached.at >= freshFor;
      showCount(element, cached.total, cached.at, stale);
      if (!stale) return;
    }
  } catch { /* Storage may be unavailable in private browsing. */ }
  try {
    const total = await fetchWindowsDownloads(fetch);
    const at = Date.now();
    showCount(element, total, at, false);
    localStorage.setItem(cacheKey, JSON.stringify({total, at}));
  } catch { /* Keep the most recent verified count and its date. */ }
}
