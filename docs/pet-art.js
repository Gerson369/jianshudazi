const clamp = (value, min = 0, max = 1) => Math.max(min, Math.min(max, value));
const point = (x, y) => ({ x, y });
const radians = deg => deg * Math.PI / 180;
const TAU = Math.PI * 2;

function smooth(t) {
  t = clamp(t);
  return t * t * (3 - 2 * t);
}

function pulse(t, start, duration) {
  const u = (t - start) / duration;
  return u > 0 && u < 1 ? Math.sin(Math.PI * u) ** 2 : 0;
}

function boxMotion(idle) {
  const t = (idle - 4200) % 16800;
  const cycle = Math.floor((idle - 4200) / 16800);
  const wave = (start, rise, end, fall) => smooth((t - start) / rise) * (1 - smooth((t - end) / fall));
  const open = cycle >= 0 && cycle % 3 === 0;
  const latch = open ? wave(10040, 300, 13240, 320) : 0;
  const lid = open ? wave(10400, 740, 12400, 780) : 0;
  const handle = cycle >= 0 && cycle % 3 !== 2 ? .78 * pulse(t, 4590, 780) + .19 * pulse(t, 5370, 440) : 0;
  return { latch, lid, handle: handle + .36 * lid };
}

function expression(s) {
  const move = !s.reduced;
  const idle = move ? s.idle : 0;
  const t = (idle - 4200) % 16800;
  const glance = start => smooth((t - start) / 460) * (1 - smooth((t - start - 1000) / 790));
  const scan = idle > 4200 ? glance(0) - glance(2790) : 0;
  const beat = s.now % 17100;
  const blink = pulse(beat, 4940, 240) + pulse(beat, 9230, 200) + pulse(beat, 9550, 170) + pulse(beat, 15130, 230);
  const e = boxMotion(idle);
  const wakeAge = s.wakeAge ?? idle;
  if (move && wakeAge < 520 && s.wakeIdle > 4200) {
    const prev = boxMotion(s.wakeIdle);
    e.lid += prev.lid * (1 - smooth(wakeAge / 300));
    e.handle += prev.handle * (1 - smooth(wakeAge / 390));
    e.latch += prev.latch * (1 - smooth((wakeAge - 300 * prev.lid) / 200));
  }
  return { ...e, blink: move ? blink : 0, lift: move ? pulse(t, 6100, 2400) : 0,
    gaze: move ? clamp(s.gaze.x + .72 * scan, -1, 1) : 0,
    down: move ? clamp(s.gaze.y, -1, 1) : 0,
    breath: move ? Math.sin(s.now * .0016) : 0, tap: move ? s.tap : 0 };
}

function spriteLayer(width, height, paint) {
  const el = document.createElement("canvas");
  el.width = width;
  el.height = height;
  paint(el.getContext("2d"));
  return el;
}

function boxLayers(body) {
  const lid = new Path2D("M-2,-2 H642 V226 Q641,267 601,272 H385 V310 Q385,330 366,330 V354 Q366,379 347,379 H316 Q294,379 294,356 V330 Q278,329 278,312 V273 H51 Q4,274 -2,247 Z");
  const handle = new Path2D("M0,-2 H640 V110 H523 V132 H461 V126 L448,113 H190 L181,130 V132 H118 V110 H0 Z");
  const tongue = new Path2D("M295,321 Q295,304 308,304 H352 Q366,304 366,319 V355 Q366,378 347,379 H316 Q295,378 295,359 Z");
  function layer(only, exclude, lowerLimit = 520) {
    return spriteLayer(640, 520, c => {
      if (only) c.clip(only);
      c.drawImage(body, 0, 0);
      c.globalCompositeOperation = "destination-out";
      for (const shape of exclude) c.fill(shape);
      c.clearRect(0, lowerLimit, 640, 520 - lowerLimit);
      c.globalCompositeOperation = "source-over";
    });
  }
  const clean = layer(null, [lid]);
  const c = clean.getContext("2d");
  const patch = spriteLayer(162, 143, pc => {
    pc.drawImage(body, 238, 272, 28, 143, 0, 0, 162, 143);
    pc.globalCompositeOperation = "destination-in";
    const gradient = pc.createLinearGradient(0, 0, 162, 0);
    for (const [p,alpha] of [[0,0],[.15,1],[.85,1],[1,0]]) gradient.addColorStop(p, 'rgba(0,0,0,'+alpha+')');
    pc.fillStyle = gradient; pc.fillRect(0, 0, 162, 143);
  });
  c.drawImage(patch, 244, 272);
  return {clean, hinged: layer(lid, [handle, tongue], 330), handle: layer(handle, []),
    tongue: layer(tongue, []), noHandle: layer(null, [handle])};
}

export async function loadArt() {
  const entries = await Promise.all(["body", "characters", "mouse", "paw"].map(async name => {
    const image = new Image();
    image.src = new URL("./art/" + name + ".webp", import.meta.url).href;
    await image.decode();
    return [name, image];
  }));
  const art = Object.fromEntries(entries);
  art.box = boxLayers(art.body);
  return art;
}

function ellipse(c, x, y, rx, ry, color, outline) {
  c.beginPath(); c.ellipse(x, y, rx, ry, 0, 0, TAU);
  c.fillStyle = color; c.fill();
  if (outline) { c.strokeStyle = outline; c.stroke(); }
}

function softShade(c, x, y, rx, ry, opacity) {
  c.save(); c.translate(x,y); c.scale(rx,ry);
  const g = c.createRadialGradient(0,0,0,0,0,1);
  g.addColorStop(0, 'rgba(69,41,22,'+opacity+')'); g.addColorStop(1, "rgba(69,41,22,0)");
  ellipse(c,0,0,1,1,g); c.restore();
}

function roundFill(c, x, y, w, h, r, fill) {
  c.fillStyle=fill; c.beginPath(); c.roundRect(x,y,w,h,r); c.fill();
}

function boxBody(c, art, e) {
  const a=art.box;
  if (e.lid + e.latch < .0001) {
    c.drawImage(e.handle > .001 ? a.noHandle : art.body, 0, 0);
  } else {
    c.drawImage(a.clean, 0, 0);
    const lidScale = 1 - .12 * e.lid;
    const tongueScale = 1 - .7 * e.latch;
    const gap = 167 * (1 - lidScale);
    const clearance = Math.sqrt(1 - tongueScale ** 2);
    const length = 73 * tongueScale * lidScale;
    softShade(c, 325-10*clearance, 105+201*lidScale+length*.7+13+21*clearance,
      48+17*clearance, length*.49+13+14*clearance, .47-.16*clearance);
    if (gap>.01) roundFill(c,8,272-gap,624,gap+1,3,"#515948");
    c.save(); c.translate(0,105); c.scale(1,lidScale); c.translate(0,-105);
    for (let spread=18;spread>=0;spread--) {
      roundFill(c,276-spread,253-spread,96+2*spread,78+2*spread,14+spread,
        'rgba(84,53,31,'+((3+(18-spread)*.8)/255)+')');
    }
    roundFill(c,297,302,68,27,8,"#c25e17"); c.drawImage(a.hinged,0,0);
    c.save(); c.translate(0,306); c.scale(1,tongueScale); c.translate(0,-306); c.drawImage(a.tongue,0,0); c.restore();
    c.restore();
    const contact=smooth(Math.max(0,1-e.latch/.14)*(1-e.lid));
    if(contact>0) { c.save(); c.globalAlpha=contact; c.drawImage(art.body,244,272,162,143,244,272,162,143); c.restore(); }
  }
  if(e.handle>.001 || e.latch+e.lid>=.0001) {
    c.save(); c.translate(0,131-26*.12*e.lid); c.scale(1,1-.22*e.handle);
    c.translate(0,-131); c.drawImage(a.handle,0,0); c.restore();
  }
  if (e.gaze || e.down || e.lift || e.blink) {
    for (const x of [208,452]) {
      c.save(); c.beginPath();c.ellipse(x,342,26,35,0,0,TAU);c.clip();
      c.drawImage(art.body,x===208?125:496,307,52,70,x-26,307,52,70); c.restore();
      c.save(); c.translate(x+14*e.gaze,342+12*e.down-9*e.lift);c.scale(1,1-.94*e.blink);
      c.beginPath();c.ellipse(0,0,22,29,0,0,TAU);c.clip();
      c.drawImage(art.body,-x,-342); c.restore();
    }
  }
}

function boxMatrix(s,e) {
  const reach = clamp((s.left.x-295)/460,-.45,1);
  return new DOMMatrix().translate(465+15*reach,338-5*e.lift+2.3*e.tap)
    .rotate(1.7*reach-1.35*e.gaze).scale(.62).translate(-320,-520);
}

function boxPalm(s,left) {
  const tip=left?s.left:s.right;
  const reach=left?clamp((tip.x-470)/260)*clamp((460-tip.y)/88):0;
  return new DOMMatrix().translate(tip.x,tip.y).rotate(-38*reach);
}

// Coordinates follow the inner wall of each opening in the 640 × 520 body sprite.
const armSockets = {
  left: {
    side: -1, wallX: 20.5, y: 336,
    rim: new Path2D("M14 305 C19 310 21 326 20.5 340 C20.5 350 19 359 16 365 L36 376 V295 H14 Z"),
    bore: new Path2D("M13 305 C18 304 21 321 20.5 340 C20.5 353 18.5 364 15 365 C7 365 3 349 3 336 C3 319 7 307 13 305 Z")
  },
  right: {
    side: 1, wallX: 622.5, y: 335,
    rim: new Path2D("M630 304 C626 307 623 318 622.5 335 C622 350 623.5 357 626 364 L604 377 V294 H630 Z"),
    bore: new Path2D("M630 304 C636 304 638 321 637 338 C636 352 632 364 627 365 C623 363 622 351 622.5 335 C623 317 627 306 630 304 Z")
  }
};

function mixPoint(a, b, t) {
  return point(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
}

function shaftCurve(socket, wrist) {
  const {side, wallX, y} = socket;
  const curve = new Path2D();
  const exit = point(wallX + side * 18, y + 2.8);
  curve.moveTo(wallX - side * 6, y - .8);
  curve.lineTo(exit.x, exit.y);
  const across = Math.max(0, (exit.x - wrist.x) * side);
  const turn = clamp(across / 240);
  const bend = Math.min(124, 50 + Math.abs(wrist.x - exit.x) * .17);
  const drop = Math.max(0, wrist.y - exit.y);
  const shoulder = point(exit.x + side * bend * (1 + .35 * turn),
    exit.y + bend * .15 + drop * .91 * turn);
  const forearm = point(wrist.x + side * across * .43 * turn, wrist.y - Math.min(61, drop * .5));

  // Split the sweep so the short section touching the bushing leaves along its axis.
  // Keeping the original final controls preserves the curvature and tangent at the hand.
  const t = .34;
  const a = mixPoint(exit, shoulder, t);
  const b = mixPoint(shoulder, forearm, t);
  const next = mixPoint(forearm, wrist, t);
  const incoming = mixPoint(a, b, t);
  const outgoing = mixPoint(b, next, t);
  const join = mixPoint(incoming, outgoing, t);
  curve.bezierCurveTo(a.x, exit.y + Math.abs(a.x - exit.x) * .15,
    incoming.x, incoming.y, join.x, join.y);
  curve.bezierCurveTo(outgoing.x, outgoing.y, next.x, next.y, wrist.x, wrist.y);
  return curve;
}

function socketTint(c, socket, deep, mid, lit) {
  const {side, wallX, y} = socket;
  const g = c.createRadialGradient(wallX - side * 5, y, 3, wallX - side * 5, y, 42);
  g.addColorStop(0, deep);
  g.addColorStop(.44, mid);
  g.addColorStop(1, lit);
  return g;
}

function drawBoxArm(c, art, s, matrix, left) {
  const socket = left ? armSockets.left : armSockets.right;
  const wrist = boxPalm(s, left).transformPoint(point(0, -43));
  const curve = shaftCurve(socket, matrix.inverse().transformPoint(wrist));
  c.save();
  transform(c, matrix);
  c.save();
  c.clip(socket.bore);
  softShade(c, socket.wallX + socket.side * 6, socket.y + 12, 20, 9, .35);
  c.restore();
  c.lineCap = "butt";
  c.lineJoin = "round";
  for (const [width, offset, deep, mid, lit] of [
    [24.8, 0, "#464c3d", "#5d6752", "#67755f"],
    [22.8, -.1, "#4b5241", "#68745d", "#7b896e"],
    [20.2, -.4, "#545b48", "#798369", "#939f81"],
    [13.1, -1.5, "#59604c", "#848e73", "#a6b194"],
    [7.4, -2.9, "#626953", "#8c977b", "#b9c3a8"]
  ]) {
    c.save();
    c.translate(0, offset);
    c.lineWidth = width;
    c.strokeStyle = socketTint(c, socket, deep, mid, lit);
    c.stroke(curve);
    c.restore();
  }
  // Only the inboard lip occludes the shaft. The outbound section passes in front of the far rim.
  c.clip(socket.rim);
  c.drawImage(art.body, 0, 0);
  c.restore();
}
function animalMatrix(s,e) {
  const reach=clamp((s.left.x+s.right.x-890)/450,-1,1);
  return new DOMMatrix().translate(465+12*reach,338+1.3*e.breath)
    .rotate(3.8*reach).scale(.83).translate(0,-376);
}

function animalHead(c,art,fox,e) {
  const col=fox?0:512;
  c.drawImage(art.characters,col,512,512,512,fox?-96:-106,fox?196:193,fox?193:213,fox?178:184);
  c.save();c.translate((fox?7:4)*e.gaze,-7*e.lift+(fox?3:6)*e.tap);
  c.translate(0,218);c.rotate(radians((fox?4.8:3.4)*e.gaze+e.breath));c.translate(0,-218);
  c.drawImage(art.characters,col,0,512,512,fox?-138:-114,fox?8:19,fox?292:227,fox?250:222);
  for (const side of [-1,1]) {
    const x=(fox?-4:4)+side*(fox?36:34),y=(fox?174:168)+side*(fox?-1:1);
    c.save();c.translate(x,y);c.scale(1,1-.90*e.blink);c.lineWidth=2.2;
    ellipse(c,0,0,fox?8.5:9,fox?10:11,fox?"#a45f23":"#825136","#593727");
    ellipse(c,2.7*e.gaze,-.8+2.7*e.down,6,8,"#39251f");
    ellipse(c,-2.4+2*e.gaze,-4.5+2.2*e.down,2.6,2.8,"#fff6da");c.restore();
  }
  c.restore();
}

function fabric(c,path,img,sample,rect) {
  c.save();c.clip(path);c.drawImage(img,...sample,...rect);c.restore();
  c.strokeStyle="#593727";c.lineWidth=2.2;c.stroke(path);
}

function foreleg(c,art,s,m,left) {
  const fox=s.skin==="fox",side=left?-1:1,tip=left?s.left:s.right;
  const root=m.transformPoint(point(side*(fox?69:77),fox?259:254));
  const dx=tip.x-root.x,dy=tip.y-root.y,length=Math.hypot(dx,dy)/.83;
  if(length<1)return;
  const bend=side*clamp((222-length)*.28,5,26),wrist=length-9,hem=clamp(length*.55,16,86);
  c.save();c.translate(root.x,root.y);c.rotate(Math.atan2(dy,dx)-Math.PI/2);c.scale(.83,.83);
  c.lineJoin="round";c.lineCap="round";
  const paw=new Path2D();
  paw.moveTo(bend-13,hem-10);paw.bezierCurveTo(bend-15,hem+8,-14,wrist-18,-15,wrist-3);
  paw.bezierCurveTo(-17,length+6,13,length+7,15,wrist+3);
  paw.bezierCurveTo(17,wrist-11,bend+10,hem+12,bend+14,hem-10);paw.closePath();
  fabric(c,paw,art.characters,fox?[226,315,34,30]:[800,287,40,34],[-46,hem-11,92,Math.max(1,length-hem+17)]);
  const sleeve=new Path2D();
  sleeve.moveTo(-19,2);sleeve.bezierCurveTo(-19,-16,17,-18,19,1);
  sleeve.bezierCurveTo(20,hem*.32,bend+18,hem*.72,bend+16,hem);
  sleeve.quadraticCurveTo(bend,hem+6,bend-16,hem);
  sleeve.bezierCurveTo(bend-18,hem*.76,-19,hem*.36,-19,2);sleeve.closePath();
  fabric(c,sleeve,art.characters,fox?[447,853,34,58]:[914,639,57,53],[-48,-18,96,hem+26]);
  c.strokeStyle=fox?"#926637":"#b78b61";c.lineWidth=3;
  c.beginPath();c.moveTo(bend-13,hem-4);c.lineTo(bend+13,hem-4);c.stroke();
  c.lineWidth=1.6;c.strokeStyle="#593727";c.beginPath();
  for(const x of [-5,5]) {c.moveTo(x,length+1);c.lineTo(x*1.12,length-3);}
  c.stroke();c.restore();
}

function transform(c,m) { c.transform(m.a,m.b,m.c,m.d,m.e,m.f); }

export function drawPet(c,art,s) {
  const e=expression(s);
  if(s.skin==="box"){
    const m=boxMatrix(s,e);
    c.save(); transform(c,m); boxBody(c,art,e);c.restore();
    drawBoxArm(c,art,s,m,false); drawBoxArm(c,art,s,m,true);
  } else {
    c.save();transform(c,animalMatrix(s,e));animalHead(c,art,s.skin==="fox",e);c.restore();
  }
}

export function drawPaws(c,art,s) {
  if(s.skin==="box"){
    for(const left of [false,true]) {
      c.save();transform(c,boxPalm(s,left));c.drawImage(art.paw,-19.1,-51.8,40,52);c.restore();
    }
  } else {
    const m=animalMatrix(s,expression(s));foreleg(c,art,s,m,true);foreleg(c,art,s,m,false);
  }
}
