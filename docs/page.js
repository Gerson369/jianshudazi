import { mountScene } from './scene.js?rev=b8d70905';

import { refreshDownloadCount } from './downloads.js?rev=20211c1e';

if (!document.documentElement.classList.contains('embedded')) {
  refreshDownloadCount(document.querySelector('#download-count'));
  const shareButton = document.getElementById('copy-site-link');
  const siteUrl = document.querySelector('link[rel="canonical"]').href;
  shareButton.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(siteUrl);
      shareButton.textContent = '链接已复制';
    } catch {
      shareButton.textContent = '复制体验页链接';
      window.prompt('复制下方链接，发给朋友', siteUrl);
    }
  });
}

const canvas = document.querySelector('#play');
const studio = document.querySelector('#studio');
const status = document.querySelector('#feedback');
const skins = [...studio.querySelectorAll('[data-skin]')];
const expand = document.querySelector('#expand');
const skinNote = document.querySelector('#skin-note');
const skinNotes = {
  box: '左手敲键，右手握鼠标。让工具箱歇一会儿，看看它的提手。',
  fox: '赤狐会用两只爪子打字。动一动鼠标，右爪就会移过去。',
  bear: '奶油熊的两只爪子会跟着按键。边打字边动鼠标时，它会低头看键盘。'
};
let scene;
let skin = 'box';

for (const button of skins) {
  button.addEventListener('click', () => {
    skin = button.dataset.skin;
    skinNote.textContent = skinNotes[skin];
    for (const item of skins) item.setAttribute('aria-pressed', String(item === button));
    scene?.setSkin(skin);
    canvas.focus({preventScroll:true});
  });
}
function showSize() {
  const large = !!document.fullscreenElement || studio.classList.contains('expanded');
  expand.setAttribute('aria-pressed', String(large));
  expand.setAttribute('aria-label', large ? '还原互动区' : '放大互动区');
  expand.querySelector('.expand-label').textContent = large ? '还原' : '放大';
}
expand.addEventListener('click', async () => {
  if (document.fullscreenElement) await document.exitFullscreen();
  else if (studio.classList.contains('expanded')) studio.classList.remove('expanded');
  else {
    try { await studio.requestFullscreen(); }
    catch { studio.classList.add('expanded'); }
  }
  showSize();
  canvas.focus({preventScroll:true});
});
document.addEventListener('fullscreenchange', showSize);
document.addEventListener('keydown', e => {
  if (e.key === 'Escape' && studio.classList.contains('expanded')) {
    studio.classList.remove('expanded'); showSize(); expand.focus();
  }
});
try {
  scene = mountScene(canvas,{onStatus: text => { status.textContent = text || '等待输入'; }});
  await scene.ready;
  scene.setSkin(skin);
  studio.classList.add('ready');
} catch {
  status.textContent = '互动加载失败，请刷新重试';
}
