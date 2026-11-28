const rows = [];
function row(x, y, keys) {
  for (const key of keys) {
    if (typeof key === 'number') { x += key; continue; }
    const [code, label, width = 1, height = 1] = key;
    rows.push({code,label,x:57+x*32.25,y:349+y*24.8,w:width*32.25-3,h:height*24.8-3});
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
export function center(key) { return {x:key.x+key.w/2,y:key.y+key.h/2}; }
export function hitKey(x,y) { return rows.find(k => x>=k.x && x<=k.x+k.w && y>=k.y && y<=k.y+k.h); }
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
export function keyboardPlate() {
  const plate=document.createElement('canvas');
  plate.width=1500;plate.height=350;
  const ctx=plate.getContext('2d');
  ctx.setTransform(2,0,0,2,-96,-682);
  panel(ctx,48,341,748,171,10,'#3f443a');
  panel(ctx,48,341,748,167,10,'#545749');
  for(const key of rows)drawKey(ctx,key,false);
  return plate;
}
