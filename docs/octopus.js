import {advanceTip,followHand,updatePoint} from './key-contact.js?rev=f1853671';
import {buttonPoints,mouseSurfacePoint} from './mouse-contact.js?rev=c47396a1';

const clamp=(n,min,max)=>Math.max(min,Math.min(max,n));
const smooth=(n)=>{const t=clamp(n,0,1);return t*t*(3-2*t);};
const point=(x,y)=>({x,y});
const distance=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y);
const radians=Math.PI/180;
const width=234;
const angles=[-112,112,-148,148,-60,60,-29,29];
const latitudes=[15,15,44,44,29,29,54,54];
const reachOrder=[0,3,2,5,4,7,6,1];
const fan=[[-177,-57],[177,-53],[-187,21],[187,25],[-145,105],[146,103],[-75,148],[76,148]];
const radius=width*.478;

function socket(head,yaw,i) {
  const angle=angles[i]*radians+yaw,latitude=latitudes[i]*radians;
  return {x:head.x+radius*Math.cos(latitude)*Math.sin(angle),
    y:head.y+radius*Math.sin(latitude),front:Math.cos(angle)>=0};
}

function idlePose(now,idle,reduced) {
  if(reduced)return {face:0,yaw:0,spin:0,wave:false,bob:0};
  const cycle=idle%16200;
  const turn=Math.max(0,Math.min(23,Math.floor((cycle-7650)*24/1400)));
  const spinning=cycle>=7650 && cycle<9050;
  const face=spinning ? 6+turn : cycle>=11500 && cycle<12600 ? 3 :
    cycle>=12600 && cycle<14500 ? 4 : now%4800>4640 ? 5 : cycle>=3950 && cycle<4950 ? 2 : 0;
  return {face,yaw:spinning?turn*Math.PI/12:0,spin:spinning?Math.sin(Math.PI*(cycle-7650)/1400):0,
    wave:cycle>=3900 && cycle<4780,bob:Math.sin(now/450)*4};
}

function mouseTargets(mouse,clicks,wheel,mouseActive,now) {
  const requests=clicks.filter(click=>click.held || now<click.end+70).map(click=>({
    id:'mouse-'+click.button,button:click.button,pos:mouseSurfacePoint(mouse,...buttonPoints[click.button])
  }));
  if(wheel.active && !requests.some(request=>request.button===1)) {
    const [x,y]=buttonPoints[1];
    requests.push({id:'wheel',pos:mouseSurfacePoint(mouse,x+wheel.x,y+wheel.y)});
  }
  if(mouseActive&&!requests.length)requests.push({id:'pointer',pos:mouse.target});
  return requests;
}

function matchArms(arms,requests) {
  const byId=new Map(requests.map(request=>[request.id,request]));
  for(const arm of arms) {
    arm.target=byId.get(arm.target?.id);
    if(arm.target)byId.delete(arm.target.id);
  }
  for(const target of byId.values()) {
    let best=null,bestDistance=Infinity;
    for(const arm of arms) {
      if(arm.target)continue;
      const d=distance(arm.root,target.pos);
      if(d<bestDistance) { best=arm;bestDistance=d; }
    }
    if(!best)break;
    best.target=target;
  }
}

export function createOctopus() {
  const arms=angles.map(()=>({tip:null,target:null,amount:0}));
  const echoes=new Map();
  let center=point(424,178),head=center,taps=0,lastTap=-Infinity;
  function place(x,y) {
    center=point(clamp(x,126,874),clamp(y,126,215));
  }
  function hitTest(x,y) {
    return Math.hypot(head.x-x,head.y-y)<=width*.49;
  }
  function tap(now) {
    taps=now-lastTap>1100 ? 1 : Math.min(8,taps+1);
    lastTap=now;
  }
  function reset() {
    for(const arm of arms) {arm.tip=null;arm.target=null;arm.amount=0;}
    echoes.clear();taps=0;lastTap=-Infinity;
  }
  function sample({now,dt,idle,reduced,notes,mouse,clicks,wheel,mouseActive,dragging=false}) {
    const pose=idlePose(now,dragging?0:idle,reduced||dragging);
    head=point(center.x,center.y+pose.bob);
    const keyboard=notes.map(note=>({id:'key-'+note.cap.code,pos:note.pos,note}));
    const mouseNotes=dragging?[]:mouseTargets(mouse,clicks,wheel,mouseActive,now);
    const hardMouse=mouseNotes.filter(request=>request.button!==undefined);
    const hover=mouseNotes.filter(request=>request.button===undefined);
    arms.forEach((arm,i)=>{arm.root=socket(head,pose.yaw,i);});
    matchArms(arms,[...hardMouse,...keyboard,...hover]);
    const ready=taps>=3 && now-lastTap<1230 ? taps : 0;
    const busy=arms.some(arm=>arm.target);
    const mouseDepths=[0,0,0];
    arms.forEach((arm,i)=>{
      const {root,target}=arm;
      const wiggle=reduced?0:Math.sin(now/170+i*.74);
      let destination=root,extension=0;
      if(target) {
        destination=target.pos;extension=1;
      } else if(pose.spin>.01 || reachOrder.indexOf(i)<ready || (pose.wave&&i===4)) {
        const [x,y]=fan[i];
        extension=pose.spin>.01?Math.min(1,pose.spin*1.65):1;
        destination=point(clamp(head.x+x+wiggle*6,12,988),
          clamp(head.y+(pose.wave&&i===4?-99:y)+wiggle*7,14,328));
        destination=updatePoint(root,destination,extension);
      }
      if(!arm.tip||arm.amount<.03)arm.tip=root;
      const blend=reduced?1:1-Math.exp(-dt/(extension>0?29:65));
      arm.amount+=(extension-arm.amount)*blend;
      if(target?.note) {
        const fresh=target.note.contactAt===null;
        arm.tip=advanceTip(arm.tip,target.note,root,reduced?1:.4,dt,now);
        if(fresh&&target.note.contactAt!==null)echoes.set(target.note.cap.code,{cap:target.note.cap,at:now});
      } else {
        arm.tip=target?.button===undefined ? updatePoint(arm.tip,destination,blend) :
          followHand(arm.tip,destination,blend,dt,true);
        if(distance(arm.tip,destination)<1)arm.tip=destination;
        if(target?.button!==undefined && arm.tip===destination)mouseDepths[target.button]=1;
      }
    });
    for(const [code,echo] of echoes)if(now-echo.at>430)echoes.delete(code);
    return {head,arms,face:pose.spin>0?pose.face:busy?1:pose.face,
      floating:reduced?[]:[...echoes.values()],mouseDepths};
  }
  return {place,position:()=>head,hitTest,tap,reset,sample};
}

function armCurve(root,tip,index) {
  const length=distance(root,tip);
  const side=index%2===0?-1:1;
  const bend=Math.min(60,length*.23);
  return [root,point(root.x+side*bend,root.y+(tip.y-root.y)*.16),
    point(tip.x+(root.x-tip.x)*.13,tip.y-(tip.y-root.y)*.28),tip];
}

function cubic(points,t) {
  const [a,b,c,d]=points,u=1-t;
  return point(u**3*a.x+3*u*u*t*b.x+3*u*t*t*c.x+t**3*d.x,
    u**3*a.y+3*u*u*t*b.y+3*u*t*t*c.y+t**3*d.y);
}

function links(ctx,curve) {
  // Step by distance along the curve so the links keep their pitch even during long reaches.
  const samples=Array.from({length:48},(_,index)=>cubic(curve,index/47));
  let carry=0;
  for(let i=1;i<samples.length;i++) {
    let start=samples[i-1];
    const end=samples[i];
    let step=distance(start,end);
    while(carry+step>=12) {
      const joint=updatePoint(start,end,(12-carry)/step);
      const progress=i/(samples.length-1);
      const half=5.5-progress*2;
      ctx.save();ctx.translate(joint.x,joint.y);ctx.rotate(Math.atan2(end.y-start.y,end.x-start.x));
      ctx.beginPath();
      if(ctx.roundRect)ctx.roundRect(-4.8,-half,9.6,half*2,2.2);
      else ctx.rect(-4.8,-half,9.6,half*2);
      ctx.fillStyle=progress<.38?'#a3af95':'#8c9a83';ctx.fill();
      ctx.lineWidth=1.15;ctx.strokeStyle='#414c42';ctx.stroke();
      ctx.beginPath();ctx.moveTo(-2.1,-half+1.8);ctx.lineTo(2.8,-half+1.8);
      ctx.lineWidth=.9;ctx.strokeStyle='#d6d9b9';ctx.stroke();ctx.restore();
      start=joint;step=distance(start,end);carry=0;
    }
    carry+=step;
  }
}

function claw(ctx,tip,previous,working) {
  ctx.save();ctx.translate(tip.x,tip.y);ctx.rotate(Math.atan2(tip.y-previous.y,tip.x-previous.x));
  const open=working?0:3.7;
  ctx.fillStyle='#d6ab62';ctx.strokeStyle='#373d39';ctx.lineWidth=1;
  ctx.beginPath();ctx.ellipse(-8,0,3.4,3.6,0,0,Math.PI*2);ctx.fill();ctx.stroke();
  for(const side of [-1,1]) {
    ctx.beginPath();ctx.moveTo(-6,side*2.2);
    ctx.quadraticCurveTo(-2,side*(4+open),0,side*open);
    ctx.quadraticCurveTo(-3,side*(open+1.2),-6,side*.8);ctx.closePath();
    ctx.fillStyle='#d4d4c4';ctx.fill();ctx.stroke();
  }
  ctx.restore();
}

function drawArm(ctx,arm,index) {
  if(arm.amount<.035 || distance(arm.root,arm.tip)<7)return;
  const curve=armCurve(arm.root,arm.tip,index),[root,b,c,tip]=curve;
  ctx.beginPath();ctx.moveTo(root.x,root.y);ctx.bezierCurveTo(b.x,b.y,c.x,c.y,tip.x,tip.y);
  ctx.lineWidth=4.2;ctx.strokeStyle='#333d38';ctx.stroke();
  ctx.lineWidth=1.4;ctx.strokeStyle='#818b77';ctx.stroke();
  links(ctx,curve);
  claw(ctx,tip,c,Boolean(arm.target));
}

export function drawOctopus(ctx,art,frame) {
  const size=width*240/225,{head,face,arms}=frame;
  arms.forEach((arm,i)=>{if(!arm.root.front)drawArm(ctx,arm,i);});
  ctx.drawImage(art,face%8*240,Math.floor(face/8)*240,240,240,head.x-size/2,head.y-size/2,size,size);
  arms.forEach((arm,i)=>{if(arm.root.front)drawArm(ctx,arm,i);});
}
