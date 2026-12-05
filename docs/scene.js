import {updatePoint, modifierKey, contactHoldMs, typingTarget, advanceTip} from './key-contact.js?rev=f1853671';
import {keyboardHand, mouseHand} from './mechanical-pose.js?rev=9a1f53fa';
import {bodyMotion, createTuningDial} from './mechanical-motion.js?rev=a1f194fe';
import {createBoxBehavior} from './box-behavior.js?rev=74f4e858';
import {readKeyboardTemplates,center,hitKey,keyboardPlate,drawKey} from './keyboard.js?rev=c1f470ce';
import {createOctopus,drawOctopus} from './octopus.js?rev=4001347f';
import {loadArt,drawPet,drawPaws} from './pet-art.js?rev=a98fb641';

import {buttonPoints, mouseSurfacePoint, clickDepth, createMouseContact} from './mouse-contact.js?rev=c47396a1';

const clamp=(v,lo,hi)=>Math.max(lo,Math.min(hi,v));
const ease=v=>{const t=clamp(v,0,1);return t*t*(3-2*t);};
const lerp=(a,b,t)=>a+(b-a)*t;
const STAGE_TOP_MARGIN = 10; // Reserve space for the raised handle in the shared input and drawing transform.

const wheelClip=new Path2D('M69 19 Q73 14 78 14 C91 10 102 23 109 37 Q114 45 104 46 L97 47 Q93 47 89 41 Q79 28 69 22 Z');
const isEditor=target=>target instanceof Element && (target.isContentEditable || !!target.closest('input,textarea,select,[role="textbox"]'));
const isControl=target=>target instanceof Element && !!target.closest('button,a,summary,[role="button"]');

// A new wheel packet can extend a run without sending the fingertip back to its start.
function sampleWheel(run,time) {
  if(!run)return {active:false,grip:0,x:0,y:0,turns:0};
  const elapsed=time-run.start;
  const limit=Math.floor((run.last-run.start+100)/330);
  const pass=Math.min(Math.floor(elapsed/330),limit),age=elapsed-330*pass;
  const place=ease(age/85),push=ease((age-85)/145),lift=ease((age-230)/100);
  const dir=run.horizontal?{x:-12*run.sign,y:0}:{x:15*run.sign,y:13*run.sign};
  const start=pass?{x:0,y:-18,grip:1}:run.entry;
  const x=lerp(lerp(start.x,dir.x,place)-2*dir.x*push,0,lift);
  const y=lerp(lerp(start.y,dir.y,place)-2*dir.y*push,-18,lift)-48*place*(1-place)-56*lift*(1-lift);
  return {active:age<405,grip:lerp(start.grip,1,place)*(1-ease((age-330)/75)),x,y,
    turns:run.base+run.sign*(pass+push),horizontal:run.horizontal,sign:run.sign};
}
function startWheel(run,sign,horizontal,time){
  const entry=sampleWheel(run,time);
  if(run && entry.active && run.sign===sign && run.horizontal===horizontal){
    const end=run.start+330*(1+Math.floor((run.last-run.start+100)/330));
    if(time<end){run.last=time;return run;}
  }
  return {sign,horizontal,start:time,last:time,entry,base:entry.turns};
}

function drawMouse(ctx,image,pose,wheel,reduced,depths) {
  const {x,y,w,h,hit}=pose;
  ctx.save();ctx.translate(x,y);ctx.scale(w/160,h/111);
  ctx.drawImage(image,0,0,160,111);
  if(wheel.active){
    ctx.save();
    if(!reduced && !wheel.horizontal){
      ctx.save();ctx.clip(wheelClip);ctx.translate(...buttonPoints[1]);ctx.rotate(49*Math.PI/180);
      ctx.strokeStyle='#c6bbab';ctx.lineWidth=2;
      for(let j=-3;j<=3;j++){
        const shift=j*10-((wheel.turns*.78)%1)*10;
        ctx.beginPath();ctx.moveTo(shift,-16);ctx.lineTo(shift,16);ctx.stroke();
      }
      ctx.restore();
    }
    ctx.translate(40,59);ctx.rotate(wheel.horizontal?wheel.sign*Math.PI/2:(wheel.sign>0?0:Math.PI));
    ctx.lineCap='round';ctx.lineJoin='round';
    ctx.beginPath();ctx.moveTo(-8,5);ctx.lineTo(0,-4);ctx.lineTo(8,5);
    ctx.strokeStyle='#664734';ctx.lineWidth=6;ctx.stroke();ctx.strokeStyle='#ffd999';ctx.lineWidth=3;ctx.stroke();
    ctx.restore();
  }
  for (let button=0; button<buttonPoints.length; button++) {
    if (depths ? depths[button]<.99 : button!==hit) continue;
    const [cx,cy]=buttonPoints[button];
    ctx.beginPath();ctx.ellipse(cx,cy,9,button===2?5.7:6.4,button===2?.26:0,0,2*Math.PI);
    ctx.strokeStyle=button===2?'#4f9dcc':'#f3a34f';ctx.lineWidth=3.8;ctx.stroke();
  }
  ctx.restore();
}
function mousePose(pointer,contact,wheel,grip){
  const w=94,depth=contact.depth;
  const h=65-5*depth,x=pointer.x-w/2,y=pointer.y-32.5+5*depth;
  const shell={x,y,w,h};
  const [bx,by]=contact.aim, [wx,wy]=buttonPoints[1];
  const target=mouseSurfacePoint(shell,lerp(bx,wx+wheel.x,grip),lerp(by,wy+wheel.y,grip));
  target.y-=9*(1-grip)*(1-depth);
  return {...shell,depth,grip,hit:contact.hit,target};
}
export function mountScene(canvas,{onStatus=()=>{},onFirstFrame,assetUrl,nativeInput=false,seed,keyboardTemplates,initialKeyboardTemplate}={}){
  const sessionSeed = seed ?? crypto.getRandomValues(new Uint32Array(1))[0];
  const dial = createTuningDial();
  const mouseContact = createMouseContact();
  const octopus = createOctopus();
  let octopusDrag=null;
  const behavior = createBoxBehavior(sessionSeed, performance.now());
  let behaviorTimer = 0, timerDue = Infinity;
  const ctx=canvas.getContext('2d');
  const layouts = readKeyboardTemplates(keyboardTemplates);
  let keyboardId = layouts.has(initialKeyboardTemplate) ? initialKeyboardTemplate : 'windows';
  let keys = layouts.get(keyboardId);
  let plate = keyboardPlate(keys);
  canvas.dataset.keyboardTemplate = keyboardId;
  const controller=new AbortController();
  const listen=(target,event,handler,options={})=>target.addEventListener(event,handler,{...options,signal:controller.signal});
  const listenInput=nativeInput?()=>{}:listen;
  const reduced=matchMedia('(prefers-reduced-motion: reduce)');
  const strikes=new Map(),buttons=new Map(),touches=new Map();
  let skin='box',art,alive=true,raf=0,visible=true,lastFrame=0,status='';
  let lastActivity=performance.now(),wakeIdle=0,wokeAt=-Infinity;
  let keyUntil=-Infinity,lastMouse=-Infinity,lastTap=-Infinity,sequence=0,roll=null;
  let lastSide='left',skinChanged=true,viewport={sx:1,dx:0,dy:0,width:1000,height:540,dpr:1};
  let pointer={x:899,y:425},smoothPointer={...pointer},left={x:240,y:316},right={...pointer},gaze={x:0,y:0};
  function boxEnabled() {
    return alive && art && ['box','radio','camera'].includes(skin) && visible && !document.hidden && !reduced.matches;
  }
  function stopBehaviorTimer() {
    clearTimeout(behaviorTimer);
    behaviorTimer = 0; timerDue = Infinity;
  }
  function scheduleBehavior() {
    if (!boxEnabled()) { stopBehaviorTimer(); return; }
    const due = behavior.nextDeadline();
    if (behaviorTimer && timerDue <= due) return;
    stopBehaviorTimer();
    timerDue = due;
    behaviorTimer = setTimeout(() => {
      behaviorTimer = 0; timerDue = Infinity;
      if (!boxEnabled()) return;
      behavior.advance(performance.now());
      scheduleBehavior();
    }, Math.max(1, due - performance.now()));
  }
  function restartBehavior(now = performance.now()) {
    stopBehaviorTimer(); behavior.reset(now);
    if (boxEnabled()) boxInput(null,now);
    else scheduleBehavior();
  }
  function boxInput(kind, now, direction) {
    if (!boxEnabled()) return;
    const typing = [...strikes.values()].some(note => note.sources.size > 0);
    const held = typing || [...buttons.values()].some(click => click.held);
    if (kind !== 'typing' && (typing || now < keyUntil)) kind = null;
    behavior.input(kind, now, held, direction);
    scheduleBehavior();
  }
  function report(value){if(status!==value){status=value;onStatus(value);}}
  function wake(now){
    const elapsed = now - lastActivity;
    if (elapsed > 4200) {
      const held = [...strikes.values()].some(key => key.sources.size > 0)
        || [...buttons.values()].some(button => button.held);
      if (!held) { wakeIdle = elapsed; wokeAt = now; }
    }
    lastActivity=now;
  }
  function press(code,source,now){
    const cap=keys.get(code);
    if(!cap)return;
    const former=strikes.get(code);
    if(former?.sources.size){former.sources.add(source);return;}
    const pos=center(cap);
    let side=pos.x<325?'left':'right';
    if(now-lastTap<245 && lastSide===side && !Array.from(strikes.values()).some(s=>s.side!==side && s.sources.size))side=side==='left'?'right':'left';
    wake(now);
    if(skin==='octopus')octopus.tap(now);
    strikes.set(code,{cap,pos,side,sources:new Set([source]),order:++sequence,began:now,contactAt:null,end:Infinity});
    lastSide=side;lastTap=now;keyUntil=now+400;boxInput('typing',now);report('键盘输入');
  }
  function release(code,source,now){
    const item=strikes.get(code);
    if(!item || !item.sources.delete(source))return;
    lastActivity = now;
    if (!item.sources.size) {
      if (!visible || document.hidden) strikes.delete(code);
      else if (item.contactAt !== null) item.end = Math.max(now,item.contactAt+contactHoldMs);
    }
    keyUntil=now+400;boxInput(null,now);
  }
  function resize(){
    const rect=canvas.getBoundingClientRect();
    const width=Math.max(1,rect.width),height=Math.max(1,rect.height),dpr=Math.min(2,window.devicePixelRatio||1);
    const sx=Math.min(width/1000,height/540);
    viewport={width,height,dpr,sx,dx:(width-1000*sx)/2,dy:(height-540*sx)/2+STAGE_TOP_MARGIN*sx};
    canvas.width=Math.round(width*dpr);canvas.height=Math.round(height*dpr);
  }
  function stagePoint(e){
    const rect=canvas.getBoundingClientRect(),{sx,dx,dy}=viewport;
    return {x:(e.clientX-rect.left-dx)/sx,y:(e.clientY-rect.top-dy)/sx};
  }
  function moveMouse(e){
    movePointer(e.clientX/Math.max(1,window.innerWidth),e.clientY/Math.max(1,window.innerHeight),performance.now());
  }
  function movePointer(x,y,now){
    pointer.x=870+60*clamp(x,0,1);
    pointer.y=402+46*clamp(y,0,1);
    lastMouse=now;wake(now);boxInput('tracking',now);
    if(!strikes.size && !buttons.size && !sampleWheel(roll,now).active)report('鼠标移动');
  }
  function pressMouse(button,source,now){
    const current=buttons.get(button);
    if(current?.held){current.sources.add(source);return;}
    wake(now);
    buttons.set(button,{button,since:now,fromDepth:clickDepth(current,now),end:Infinity,held:true,sources:new Set([source]),order:++sequence});
    mouseContact.sample(buttons.values(),now,reduced.matches);
    lastMouse=now;boxInput('clicking',now);report(['鼠标左键','鼠标中键','鼠标右键'][button]);
  }
  function releaseMouse(button,source,now){
    const stroke=buttons.get(button);
    if (!stroke?.sources.delete(source) || stroke.sources.size) return;
    lastActivity = now;
    stroke.held = false;
    stroke.end = Math.max(now, stroke.since + (skin==='octopus'?140:95));
    boxInput(null,now);
  }
  function reset(settle = false){
    const now = performance.now();
    if (settle) wake(now);
    else { wakeIdle = 0; wokeAt = -Infinity; }
    const draggedPointer=octopusDrag?.pointer;
    octopusDrag=null;
    if(draggedPointer!==undefined && canvas.hasPointerCapture(draggedPointer))
      canvas.releasePointerCapture(draggedPointer);
    octopus.reset();
    strikes.clear();buttons.clear();mouseContact.reset();touches.clear();roll=null;keyUntil=lastTap=lastMouse=-Infinity;
    if (!settle) skinChanged = true;
    if (settle) boxInput(null,now); else restartBehavior(now);
    lastActivity=now;report('待机');
  }
  listenInput(window,'keydown',e=>{
    if(isEditor(e.target)||e.isComposing||!keys.has(e.code))return;
    if(isControl(e.target) && ['Enter','Space','Tab'].includes(e.code))return;
    const modifier=modifierKey(e.code);
    if((e.metaKey||e.ctrlKey||e.altKey) && !modifier && document.activeElement!==canvas)return;
    if(document.activeElement===canvas && !e.metaKey && !e.ctrlKey && !e.altKey && ['Space','Home','End','PageUp','PageDown','ArrowLeft','ArrowRight','ArrowUp','ArrowDown'].includes(e.code))e.preventDefault();
    press(e.code,'keyboard',performance.now());
  });
  listenInput(window,'keyup',e=>release(e.code,'keyboard',performance.now()));
  // Chording sends pointermove for intermediate presses/releases, not another pointerdown.
  const buttonMasks=[1,4,2];
  function syncMouseButtons(source,mask,now){
    buttonMasks.forEach((bit,button)=>{
      if(mask & bit)pressMouse(button,source,now);
      else releaseMouse(button,source,now);
    });
  }

  const observe={capture:true,passive:true};
  listenInput(window,'pointermove',e=>{
    if(octopusDrag?.pointer===e.pointerId){
      const pos=stagePoint(e);
      octopus.place(pos.x+octopusDrag.dx,pos.y+octopusDrag.dy);
      lastActivity=performance.now();
      return;
    }
    if(e.pointerType==='mouse'){
      moveMouse(e);
      syncMouseButtons(e.pointerId,e.buttons,performance.now());
    }else if(touches.get(e.pointerId)==='mouse')moveMouse(e);
  },observe);
  listenInput(window,'pointerdown',e=>{
    if(e.button<0||e.button>2)return;
    const now=performance.now(),onCanvas=e.target===canvas;
    if(onCanvas)canvas.focus({preventScroll:true});
    const pos=onCanvas && stagePoint(e);
    if(skin==='octopus' && !octopusDrag && e.button===0 && pos && octopus.hitTest(pos.x,pos.y)){
      const head=octopus.position();
      octopusDrag={pointer:e.pointerId,dx:head.x-pos.x,dy:head.y-pos.y};
      canvas.setPointerCapture(e.pointerId);
      lastActivity=now;report('拖动八爪鱼');
      return;
    }
    if(e.pointerType==='mouse'){
      moveMouse(e);syncMouseButtons(e.pointerId,e.buttons,now);
      return;
    }
    const key=pos && hitKey(pos.x,pos.y,keys);
    if(key){touches.set(e.pointerId,key.code);press(key.code,e.pointerId,now);}
    else{touches.set(e.pointerId,'mouse');moveMouse(e);pressMouse(0,e.pointerId,now);}
    if(onCanvas)canvas.setPointerCapture(e.pointerId);
  },observe);
  function endPointer(e){
    if(octopusDrag?.pointer===e.pointerId){octopusDrag=null;lastActivity=performance.now();return;}
    const source=touches.get(e.pointerId),now=performance.now();
    if(source==='mouse')releaseMouse(0,e.pointerId,now);
    else if(source)release(source,e.pointerId,now);
    else if(e.pointerType==='mouse')syncMouseButtons(e.pointerId,e.type==='pointercancel'?0:e.buttons,now);
    touches.delete(e.pointerId);
  }
  listenInput(window,'pointerup',endPointer,observe);
  listenInput(window,'pointercancel',endPointer,observe);
  listenInput(canvas,'lostpointercapture',e=>{if(touches.has(e.pointerId)||octopusDrag?.pointer===e.pointerId)endPointer(e);});
  listenInput(canvas,'contextmenu',e=>e.preventDefault());
  listenInput(canvas,'auxclick',e=>{if(e.button===1)e.preventDefault();});
  listenInput(canvas,'mousedown',e=>{if(e.button===1)e.preventDefault();});
  const isWheelInput=e=>!e.ctrlKey && !e.metaKey && !!(e.deltaY||e.deltaX);
  // Only the interactive canvas consumes scrolling; the rest of the document stays native.
  listenInput(canvas,'wheel',e=>{if(isWheelInput(e))e.preventDefault();},{passive:false});
  listenInput(window,'wheel',e=>{
    if(!isWheelInput(e))return;
    const unit=e.deltaMode===1 ? 30 : e.deltaMode===2 ? 120 : 1;
    scroll(e.deltaX*unit,e.deltaY*unit,performance.now());
  },observe);
  function scroll(dx,dy,now){
    const horizontal=Math.abs(dx)>Math.abs(dy);
    // DOM deltaY is positive toward the bottom, the painted wheel's positive turn is up.
    const sign=Math.sign(horizontal?dx:-dy);
    if (skin==='radio' || skin==='camera') dial.turn(clamp((horizontal ? dx : -dy)/100,-2,2),now);
    roll=startWheel(roll,sign,horizontal,now);
    lastMouse=now;wake(now);boxInput('scrolling',now,sign);report(horizontal?(sign>0?'滚轮向右':'滚轮向左'):(sign>0?'滚轮向上':'滚轮向下'));
  }
  listenInput(window,'blur',()=>reset(true));
  function input(event){
    if(!nativeInput || !alive || !event)return false;
    const now=performance.now();
    switch(event.kind){
      case 'key':
        if(!keys.has(event.code) || typeof event.down!=='boolean')return false;
        if(event.down)press(event.code,'native',now);else release(event.code,'native',now);
        break;
      case 'pointer': {
        if(!Number.isFinite(event.x)||!Number.isFinite(event.y)||!Number.isInteger(event.buttons))return false;
        const x=clamp(event.x,0,1),y=clamp(event.y,0,1);
        if(pointer.x!==870+60*x || pointer.y!==402+46*y)movePointer(x,y,now);
        syncMouseButtons('native',event.buttons,now);
        break;
      }
      case 'wheel':
        if(!Number.isFinite(event.dx)||!Number.isFinite(event.dy)||!(event.dx||event.dy))return false;
        scroll(event.dx,event.dy,now);
        break;
      case 'reset':reset(true);break;
      default:return false;
    }
    return true;
  }
  function animate(now){
    raf=0;
    if(!alive||!art||!visible||document.hidden)return;
    const dt=clamp(now-lastFrame,1,80);lastFrame=now;
    const idle=now-lastActivity;
    for(const [code,s] of strikes)if(now>s.end)strikes.delete(code);
    for(const [b,s] of buttons)if(now>s.end+100)buttons.delete(b);
    const ordered=Array.from(strikes.values()).sort((a,b)=>b.order-a.order);
    // Keep a lone short tap across a stalled frame. Coalesce old, released inputs in a burst.
    const notes=ordered.filter((note,index)=>{
      if(index && !note.sources.size && note.contactAt===null && now-note.began>145){
        strikes.delete(note.cap.code);
        return false;
      }
      return true;
    });
    const held=notes.filter(s=>s.sources.size);
    const clicks=Array.from(buttons.values());
    const wheel=sampleWheel(roll,now);
    const mouseActive=Boolean(clicks.length||now-lastMouse<430||wheel.active);
    const k=reduced.matches||skinChanged?1:1-Math.exp(-dt/38);
    smoothPointer=updatePoint(smoothPointer,pointer,k);
    const contact=mouseContact.sample(clicks,now,reduced.matches);
    const mouse=mousePose(smoothPointer,contact,wheel,reduced.matches || clicks.length ? 0 : wheel.grip);
    const box=['box','radio','camera'].includes(skin);
    const oneTypingHand = box || mouseActive;
    const multiArm=skin==='octopus';
    const leftNote = multiArm ? null : typingTarget(oneTypingHand ? notes : notes.filter(note => note.side === 'left'));
    const rightNote = oneTypingHand || multiArm ? null : typingTarget(notes.filter(note => note.side === 'right'));
    const leftRest = box ? {x:240,y:316} : center(keys.get('KeyF'));
    const rightRest = oneTypingHand ? mouse.target : center(keys.get('KeyJ'));
    left = advanceTip(left, leftNote, leftRest, k, dt, now);
    // The contacted fingertip and the small wheel must stay in phase.
    const rightBlend=reduced.matches||skinChanged?1:wheel.active&&mouseActive?1-Math.exp(-dt/14):k;
    let gripBlend = rightBlend;
    if ((skin === 'radio' || skin === 'camera') && (clicks.length || mouse.grip > 0)) {
      // Contact already follows the mechanical path between button surfaces.
      gripBlend = 1;
    }
    right = advanceTip(right, rightNote, rightRest, gripBlend, dt, now);
    const keyboardLook=held[0]||notes[0];
    if(keyboardLook)lastKeyPoint=keyboardLook.pos;
    const goal=held.length||now<keyUntil ? lastKeyPoint : mouseActive && (lastMouse>=keyUntil||clicks.some(c=>c.held)) ? smoothPointer : null;
    let look={x:0,y:0};
    if(goal){const dx=goal.x-465,dy=goal.y-194,len=Math.hypot(dx,dy)||1;look={x:dx/len,y:dy/len};}
    gaze=updatePoint(gaze,look,k);
    const tap=reduced.matches?0:clamp(1-(now-lastTap)/165,0,1);
    const state={skin,now,idle:held.length||clicks.some(c=>c.held)?0:idle,left,right,gaze,tap,reduced:reduced.matches,wakeIdle,wakeAge:now-wokeAt,
      boxBehavior:box ? behavior.sample(now) : null};
    const mechanical = skin === 'radio' || skin === 'camera';
    if (mechanical) {
      const contactAge = leftNote?.contactAt == null || reduced.matches ? -1 : now - leftNote.contactAt;
      state.leftHand = keyboardHand(left.x - leftRest.x, left.y - leftRest.y, contactAge);
      const wheelFinger = reduced.matches ? {x:0,y:0,grip:Number(wheel.active)} : wheel;
      state.rightHand = mouseHand(mouse,contact.depths,wheelFinger,clamp((smoothPointer.x - 900)/30,-1,1));
      state.hardwareMotion=bodyMotion(state.boxBehavior,dial.at(now),clickDepth(buttons.get(0),now),reduced.matches);
    }
    skinChanged=false;
    const {dpr,sx,dx,dy}=viewport;
    ctx.setTransform(1,0,0,1,0,0);ctx.clearRect(0,0,canvas.width,canvas.height);
    ctx.setTransform(dpr*sx,0,0,dpr*sx,dpr*dx,dpr*dy);
    const frame=multiArm ? octopus.sample({now,dt,idle:state.idle,reduced:state.reduced,notes,
      mouse,clicks,wheel,mouseActive,dragging:Boolean(octopusDrag)}) : null;
    ctx.drawImage(plate,48,341,750,175);
    for(const note of notes)if(note.contactAt!==null)drawKey(ctx,note.cap,true);
    if(frame){
      drawMouse(ctx,art.mouse,mouse,wheel,state.reduced,contact.depths.map((depth,i)=>depth*frame.mouseDepths[i]));
      drawOctopus(ctx,art.octopus,frame);
      for(const {cap,at} of frame.floating){
        const age=now-at,w=Math.min(45,cap.w),pos=center(cap);
        ctx.save();ctx.globalAlpha=1-age/430;
        drawKey(ctx,{...cap,w,x:pos.x-w/2,y:cap.y-9-age*.15},false);
        ctx.restore();
      }
    }else{
      drawPet(ctx,art,state);
      drawMouse(ctx,art.mouse,mouse,wheel,state.reduced,mechanical ? contact.depths : null);
      drawPaws(ctx,art,state);
    }
    if(onFirstFrame){onFirstFrame();onFirstFrame=null;}
    if(idle>1250&&!held.length&&!clicks.length)report('待机');
    raf=requestAnimationFrame(animate);
  }
  let lastKeyPoint=center(keys.get('KeyF'));
  function schedule(){if(alive&&art&&visible&&!document.hidden&&!raf)raf=requestAnimationFrame(animate);}
  listen(reduced,'change',()=>restartBehavior());
  listen(document,'visibilitychange',()=>{if(document.hidden){reset();cancelAnimationFrame(raf);raf=0;}else {restartBehavior();schedule();}});
  const ro=new ResizeObserver(resize);ro.observe(canvas);resize();
  const io=new IntersectionObserver(entries=>{
    const wasVisible = visible;
    visible = entries[entries.length - 1].isIntersecting;
    if (visible) {
      if (!wasVisible) restartBehavior();
      schedule();
    } else {
      stopBehaviorTimer(); cancelAnimationFrame(raf); raf = 0;
      // Completed taps have no visible frame to paint. Preserve physically held inputs.
      for (const [code, note] of strikes) if (!note.sources.size) strikes.delete(code);
    }
  });
  io.observe(canvas);
  const ready=loadArt(assetUrl,nativeInput).then(loaded=>{art=loaded;restartBehavior();schedule();});
  function setKeyboardTemplate(id) {
    if (!layouts.has(id)) return false;
    if (keyboardId === id) return true;
    keyboardId = id;
    keys = layouts.get(id);
    plate = keyboardPlate(keys);
    canvas.dataset.keyboardTemplate = id;
    reset();
    schedule();
    return true;
  }
  let requestedSkin = skin;
  async function setSkin(value) {
    if (!['box','radio','camera','octopus','fox','bear'].includes(value)) return false;
    requestedSkin = value;
    if (!art) await ready;
    if (value !== skin && ['radio','camera','octopus'].includes(value)) await art.prepareSkin(value);
    if (!alive || value !== requestedSkin) return false;
    if (value !== skin) { skin = value; dial.reset(); reset(); schedule(); }
    return true;
  }
  return {ready,input,setKeyboardTemplate,setSkin,destroy(){alive=false;stopBehaviorTimer();controller.abort();ro.disconnect();io.disconnect();cancelAnimationFrame(raf);}};
}
