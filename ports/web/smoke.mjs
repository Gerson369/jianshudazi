// Usage: node ports/web/smoke.mjs /path/to/chromium [stage.html]
// Uses Chromium's private debugging pipe and a temporary profile; never sends system input.
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { setTimeout as sleep } from 'node:timers/promises';

const chrome = process.argv[2] || process.env.CHROME_BIN;
if (!chrome) throw Error('Pass a Chromium executable or set CHROME_BIN');
const url = process.argv[3] ? pathToFileURL(resolve(process.argv[3])).href : new URL('stage.html', import.meta.url).href;
const profile = await mkdtemp(join(tmpdir(), 'buddy-stage-'));
const proc = spawn(chrome, ['--headless', '--disable-gpu', '--no-first-run', '--disable-background-networking',
  '--remote-debugging-pipe', '--user-data-dir=' + profile, ...(process.getuid?.() === 0 ? ['--no-sandbox'] : []), 'about:blank'],
  { stdio: ['ignore', 'ignore', 'inherit', 'pipe', 'pipe'], windowsHide: true });
const exited = new Promise(resolve => { proc.once('close', resolve); proc.once('error', resolve); });
const pending = new Map(), errors = [], network = [];
let buffer = '', serial = 0;
proc.stdio[4].setEncoding('utf8').on('data', chunk => {
  buffer += chunk;
  let end;
  while ((end = buffer.indexOf('\0')) >= 0) {
    const msg = JSON.parse(buffer.slice(0, end)); buffer = buffer.slice(end + 1);
    if (msg.id && pending.has(msg.id)) pending.get(msg.id)(msg);
    if (msg.method === 'Runtime.exceptionThrown') errors.push(msg.params.exceptionDetails.text);
    if (msg.method === 'Network.requestWillBeSent' && /^https?:/.test(msg.params.request.url)) network.push(msg.params.request.url);
  }
});
function cmd(method, params = {}, sessionId) {
  const id = ++serial;
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => { pending.delete(id); reject(Error('Timed out: ' + method)); }, 15000);
    pending.set(id, m => { pending.delete(id); clearTimeout(timer); m.error ? reject(Error(m.error.message)) : resolve(m.result); });
    proc.stdio[3].write(JSON.stringify({ id, method, params, sessionId }) + '\0');
  });
}
try {
  const {targetId} = await cmd('Target.createTarget', {url:'about:blank'});
  const {sessionId} = await cmd('Target.attachToTarget', {targetId,flatten:true});
  const page = (method, params) => cmd(method, params, sessionId);
  const evaluate = async expression => {
    const res = await page('Runtime.evaluate', { expression, awaitPromise:true, returnByValue:true });
    if (res.exceptionDetails) throw Error(res.exceptionDetails.exception?.description || res.exceptionDetails.text);
    return res.result.value;
  };
  await page('Runtime.enable'); await page('Network.enable');
  await page('Network.setBlockedURLs', {urls:['http://*','https://*']});
  await page('Emulation.setDeviceMetricsOverride', {width:1000,height:540,deviceScaleFactor:1,mobile:false});
  await page('Page.navigate', {url});
  const until = async (expr, ms=6000) => {
    const end=Date.now()+ms;
    while(Date.now()<end) { if(await evaluate(expr))return; await sleep(40); }
    throw Error('Failed browser assertion: '+expr);
  };
  await until('window.buddyReady===true');
  const input = event => evaluate('buddyInput('+JSON.stringify(event)+')');
  const status = () => evaluate('play.dataset.status');
  const pixel = (x,y) => 'Array.from(play.getContext("2d").getImageData('+x+','+y+',1,1).data).join(",")';
  assert.equal(await evaluate(pixel(0,0)), '0,0,0,0');
  assert.equal(await evaluate(pixel(196,501)), '244,238,222,255');
  assert.equal(await input({kind:'key',code:'Space',down:true}),true);
  await until(pixel(196,501)+'==="241,160,82,255"');
  await input({kind:'key',code:'Space',down:false});
  await until(pixel(196,501)+'==="244,238,222,255"');
  const setLayout = id => evaluate('keyBuddy.setKeyboardTemplate('+JSON.stringify(id)+')');
  const orange = (x,y,w,h) => 'Array.from(play.getContext("2d").getImageData('+[x,y,w,h]+').data).some((r,i,d)=>!(i%4)&&r===241&&d[i+1]===160&&d[i+2]===82)';
  const nativeDefault = await evaluate('play.dataset.keyboardTemplate');
  for (const id of ['windows', 'macos', 'linux', 'windows-tkl', 'macos-tkl', 'linux-tkl']) {
    assert.equal(await setLayout(id), true);
    assert.equal(await evaluate('play.dataset.keyboardTemplate'), id);
    const compact = id.endsWith('-tkl'), mac = id.startsWith('macos');
    const offset = compact ? 70 : 0;
    const commandX = (mac ? 138 : 97) + offset, optionX = (mac ? 97 : 138) + offset;
    for (const [code, x, otherX] of [['MetaLeft',commandX,optionX], ['AltLeft',optionX,commandX]]) {
      assert.equal(await input({kind:'key', code, down:true}), true);
      await until(orange(x,492,29,18));
      assert.equal(await evaluate(orange(otherX,492,29,18)), false);
      await input({kind:'key', code, down:false});
      await until('!'+orange(x,492,29,18));
    }
    assert.equal(await input({kind:'key',code:'Numpad3',down:true}), !compact);
    await input({kind:'key',code:'Numpad3',down:false});
  }
  assert.equal(await setLayout('typo'), false);
  assert.equal(await evaluate('play.dataset.keyboardTemplate'), 'linux-tkl');
  await setLayout(nativeDefault);
  for(const code of ['KeyA','ShiftLeft','Numpad3','ArrowRight']){
    assert.equal(await input({kind:'key',code,down:true}),true);
    await input({kind:'key',code,down:false});
  }
  await input({kind:'reset'});
  for(const [buttons,expected] of [[0,'鼠标移动'],[1,'鼠标左键'],[3,'鼠标右键'],[4,'鼠标中键']]){
    await input({kind:'pointer',x:.8,y:.32,buttons});assert.equal(await status(),expected);
  }
  await input({kind:'pointer',x:.8,y:.32,buttons:0});
  for(const [dx,dy,expected] of [[0,-1,'滚轮向上'],[0,1,'滚轮向下'],[-1,0,'滚轮向左'],[1,0,'滚轮向右']]){
    await input({kind:'wheel',dx,dy});assert.equal(await status(),expected);
  }
  const portraits=[];
  for(const skin of ['radio','camera','fox','bear','box']){
    assert.equal(await input({kind:'skin',skin}),true);
    portraits.push(await evaluate('new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve(play.toDataURL()))))'));
  }
  assert.equal(new Set(portraits).size,5);
  assert.equal(await input({kind:'reset'}),true);assert.equal(await status(),'待机');
  assert.equal(await input({kind:'key',code:'UnknownKey',down:true}),false);
  assert.deepEqual(errors,[]);assert.deepEqual(network,[]);
  console.log('Offline file: stage painted, transparent corner, six template switches, modifier contact pixels, physical key contact/release, chords, wheel, five skins and reset passed.');
} finally {
  proc.kill();await exited;
  await rm(profile,{recursive:true,force:true,maxRetries:4,retryDelay:150});
}
