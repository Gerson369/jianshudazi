const releases = 'https://api.github.com/repos/Gerson369/jianshudazi/releases';
const installer = /^JianShuDaZi-(?:v\d+\.\d+\.\d+-windows-(?:x64|x86|arm64)\.zip|macOS-universal\.zip|linux-amd64\.deb)$/i;

export async function fetchDesktopDownloads(request) {
  let total = 0;
  for (let page = 1; ; page++) {
    const response = await request(`${releases}?per_page=100&page=${page}`, {
      credentials: 'omit', cache: 'no-store', signal: AbortSignal.timeout?.(8000)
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

export async function refreshDownloadCount(element) {
  const value = element?.querySelector('[data-download-value]');
  const status = element?.querySelector('[data-download-status]');
  if (!value || !status) return;

  value.textContent = '—';
  status.textContent = '正在查询 GitHub';
  try {
    const total = await fetchDesktopDownloads(fetch);
    value.textContent = total.toLocaleString('zh-CN');
    status.textContent = '已获取最新统计';
  } catch {
    status.textContent = '统计暂不可用';
  }
}
