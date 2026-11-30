const rows = [];
const unitX = 32.25, unitY = 24.8;
function keyCap(code, label, x, y, width, height) {
  return {code, label, x:57+x*unitX, y:349+y*unitY, w:width*unitX-3, h:height*unitY-3};
}
function row(x, y, keys) {
  for (const key of keys) {
    if (typeof key === 'number') { x += key; continue; }
    const [code, label, width = 1, height = 1] = key;
    rows.push(keyCap(code,label,x,y,width,height));
    x += width;
  }
}
const letters = text => [...text].map(letter => ['Key'+letter, letter]);
const numbered = text => [...text].map(digit => ['Digit'+digit, digit]);
const numpad = text => [...text].map(digit => ['Numpad'+digit, digit]);

row(0,0,[['Escape','Esc'],1,...Array.from({length:4},(_,i)=>['F'+(i+1),'F'+(i+1)]),.5,...Array.from({length:4},(_,i)=>['F'+(i+5),'F'+(i+5)]),.5,...Array.from({length:4},(_,i)=>['F'+(i+9),'F'+(i+9)])]);
row(0,1.3,[['Backquote','`'],...numbered('1234567890'),['Minus','−'],['Equal','='],['Backspace','Back',2]]);
row(0,2.3,[['Tab','Tab',1.5],...letters('QWERTYUIOP'),['BracketLeft','['],['BracketRight',']'],['Backslash','\\',1.5]]);
row(0,3.3,[['CapsLock','Caps',1.75],...letters('ASDFGHJKL'),['Semicolon',';'],['Quote',"'"],['Enter','Enter',2.25]]);
row(0,4.3,[['ShiftLeft','Shift',2.25],...letters('ZXCVBNM'),['Comma',','],['Period','.'],['Slash','/'],['ShiftRight','Shift',2.75]]);
row(0,5.3,[['ControlLeft','Ctrl',1.25],['MetaLeft','Win',1.25],['AltLeft','Alt',1.25],['Space','Space',6.25],['AltRight','Alt',1.25],['MetaRight','Win',1.25],['ContextMenu','☰',1.25],['ControlRight','Ctrl',1.25]]);
row(15.35,0,[['PrintScreen','Prt'],['ScrollLock','Scr'],['Pause','Pau']]);
row(15.35,1.3,[['Insert','Ins'],['Home','Home'],['PageUp','Pg↑']]);
row(15.35,2.3,[['Delete','Del'],['End','End'],['PageDown','Pg↓']]);
row(16.35,4.3,[['ArrowUp','↑']]);
row(15.35,5.3,[['ArrowLeft','←'],['ArrowDown','↓'],['ArrowRight','→']]);
row(18.7,0,[['LaunchApp2','Calc'],['AudioVolumeMute','Mute'],['AudioVolumeDown','Vol−'],['AudioVolumeUp','Vol+']]);
row(18.7,1.3,[['NumLock','Num'],['NumpadDivide','/'],['NumpadMultiply','×'],['NumpadSubtract','−']]);
row(18.7,2.3,[...numpad('789'),['NumpadAdd','+',1,2]]);
row(18.7,3.3,numpad('456'));
row(18.7,4.3,[...numpad('123'),['NumpadEnter','↵',1,2]]);
row(18.7,5.3,[['Numpad0','0',2],['NumpadDecimal','.']]);

export const keys = new Map(rows.map(key => [key.code,key]));
function centeredKeyboard(caps) {
  const right = Math.max(...caps.map(key => key.x + key.w));
  const fullRight = Math.max(...rows.map(key => key.x + key.w));
  const offset = (fullRight - right) / 2;
  return new Map(caps.map(key => [key.code, {...key, x:key.x + offset}]));
}
export function readKeyboardTemplates(xml) {
  const layouts = new Map([['windows', keys]]);
  if (!xml) return layouts;
  const doc = new DOMParser().parseFromString(xml, 'application/xml');
  if (doc.documentElement.nodeName !== 'layouts') throw Error('Invalid keyboard catalog');
  for (const layout of doc.documentElement.children) {
    const caps = Array.from(layout.children, item => keyCap(
      item.getAttribute('code'), item.getAttribute('label'),
      Number(item.getAttribute('x')), Number(item.getAttribute('y')),
      Number(item.getAttribute('w') || 1), Number(item.getAttribute('h') || 1)
    ));
    layouts.set(layout.getAttribute('id'), centeredKeyboard(caps));
  }
  const windowsTkl = Array.from(layouts.get('linux-tkl').keys(), code => keys.get(code));
  layouts.set('windows-tkl', centeredKeyboard(windowsTkl));
  return layouts;
}
export function center(key) { return {x:key.x+key.w/2,y:key.y+key.h/2}; }
export function hitKey(x, y, layout = keys) {
  for (const k of layout.values()) {
    if (x >= k.x && x <= k.x+k.w && y >= k.y && y <= k.y+k.h) return k;
  }
}
function panel(ctx,x,y,w,h,r,fill) {
  ctx.beginPath();ctx.roundRect(x,y,w,h,r);ctx.fillStyle=fill;ctx.fill();
}
export function drawKey(ctx,key,pressed) {
  const {x,y,w,h,label}=key;
  panel(ctx,x,y+1,w,h,3.2,pressed?'#a85f24':'#aaa991');
  panel(ctx,x,y+(pressed?1.5:0),w,h-1.5,3,pressed?'#f1a052':'#f4eede');
  ctx.fillStyle='#353a30';ctx.textAlign='center';ctx.textBaseline='middle';
  ctx.font=(label.length>=4?'11.7':'14.1')+'px "Segoe UI",Arial,sans-serif';
  ctx.fillText(label,x+w/2,y+h/2+(pressed?1.5:0),w-2);
}
export function keyboardPlate(layout = keys) {
  const plate=document.createElement('canvas');
  plate.width=1500;plate.height=350;
  const ctx=plate.getContext('2d');
  ctx.setTransform(2,0,0,2,-96,-682);
  const caps = Array.from(layout.values());
  const left = Math.round(Math.min(...caps.map(key => key.x)) - 9);
  const right = Math.round(Math.max(...caps.map(key => key.x + key.w)) + 10);
  panel(ctx,left,341,right-left,171,10,'#3f443a');
  panel(ctx,left,341,right-left,167,10,'#545749');
  for(const key of caps)drawKey(ctx,key,false);
  return plate;
}
