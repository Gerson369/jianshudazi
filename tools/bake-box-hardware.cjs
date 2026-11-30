// Developer tool. Requires Node, Playwright with Chrome, and Python with NumPy/Pillow.
// These dependencies are used to bake the artwork, never by the desktop application.
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const {createHash} = require('node:crypto');
const {execFileSync} = require('node:child_process');
const {chromium} = require(process.env.PLAYWRIGHT_MODULE || 'playwright');

const project = path.resolve(__dirname, '..');
const site = path.join(project, 'docs');
const renderer = fs.readFileSync(path.join(site, 'box-hinge.js'));
const revision = createHash('sha256').update(renderer).digest('hex');
const gripRect = [0,-18,640,187];
const tracks = [
  {name:'cover', rect:[0,169,640,258], steps:64},
  {name:'grip-low', rect:gripRect, steps:64},
  {name:'grip-high', rect:gripRect, steps:64},
  {name:'flap', rect:[229,229,206,200], steps:48, exact:true},
  {name:'grip-neutral', rect:gripRect, steps:64}
];

async function loadRenderer(page) {
  await page.route('http://artwork.test/**', route => {
    const name = new URL(route.request().url()).pathname;
    if(name === '/')return route.fulfill({contentType:'text/html', body:'<!doctype html><html lang="zh"></html>'});
    const isPortrait = name === '/art/body.webp';
    const file = isPortrait ? path.join(project,'src/body.png') : path.join(site,name.slice(1));
    if(!fs.existsSync(file))return route.abort();
    const contentType = name.endsWith('.js') ? 'text/javascript' : isPortrait ? 'image/png' : 'image/webp';
    return route.fulfill({body:name==='/box-hinge.js' ? renderer : fs.readFileSync(file), contentType});
  });
  await page.goto('http://artwork.test/');
  return page.evaluate(async steps => {
    const {loadArt} = await import('./pet-art.js');
    const {boxHardware} = await import('./box-motion.js');
    window.toolbox = await loadArt();
    // Find the two parts of the real cycle rather than assuming its duration.
    let peak = 0, seated = 0;
    for(let ms=8; ms<=30000; ms+=8) {
      const height = boxHardware(ms).lid;
      if(!peak && height===1)peak=ms;
      if(peak && height===0){seated=ms; break;}
    }
    if(!seated)throw new Error('The toolbox did not complete a full lid cycle.');
    function handleAtHeight(height, rising) {
      let low=rising ? 0 : peak, high=rising ? peak : seated;
      for(let i=0; i<40; i++) {
        const mid=(low+high)/2;
        if((boxHardware(mid).lid<height)===rising)low=mid; else high=mid;
      }
      return boxHardware((low+high)/2).handle;
    }
    return Array.from({length:steps+1}, (_,i)=>{
      const height=i/steps, center=.32*height;
      return i===0 || i===steps ? [center,center] :
        [handleAtHeight(height,true),handleAtHeight(height,false)];
    });
  }, tracks[0].steps);
}

function drawSample({track,index,limits}) {
  const amount=index/track.steps, tongueOnly=track.name==='flap';
  const lid=tongueOnly ? 0 : amount, latch=tongueOnly ? amount : 1;
  let handle=.32*lid;
  if(track.name==='grip-low')handle=limits[0];
  if(track.name==='grip-high')handle=limits[1];
  const [x,y,width,height]=track.rect;
  const frame=document.createElement('canvas');
  frame.width=width; frame.height=height;
  const brush=frame.getContext('2d');
  brush.translate(-x,-y);
  if(lid===0 && latch===0)brush.drawImage(window.toolbox.body,0,0);
  else window.toolbox.drawHingedLid(brush,{lid,latch,handle});
  return frame.toDataURL('image/png').split(',')[1];
}

async function capture(output) {
  const browser=await chromium.launch({channel:'chrome',headless:true});
  try {
    const page=await browser.newPage();
    const limits=await loadRenderer(page);
    for(const track of tracks) {
      for(let index=0;index<=track.steps;index++) {
        const png=await page.evaluate(drawSample,{track,index,limits:limits[index]});
        const name=track.name+'-'+String(index).padStart(3,'0')+'.png';
        fs.writeFileSync(path.join(output,name),Buffer.from(png,'base64'));
      }
    }
    fs.writeFileSync(path.join(output,'manifest.json'),JSON.stringify({tracks,limits,revision}));
  } finally {
    await browser.close();
  }
}

async function build() {
  const scratch=fs.mkdtempSync(path.join(os.tmpdir(),'keybuddy-hardware-'));
  try {
    await capture(scratch);
    execFileSync(process.env.PYTHON || 'python',[path.join(__dirname,'pack-box-hardware.py'),scratch],{stdio:'inherit'});
  } finally {
    if(path.dirname(path.resolve(scratch))===path.resolve(os.tmpdir()) &&
       path.basename(scratch).startsWith('keybuddy-hardware-'))fs.rmSync(scratch,{recursive:true,force:true});
  }
}

build().catch(error=>{console.error(error);process.exitCode=1;});
