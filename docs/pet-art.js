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

function boxLayers(body, parts) {
  const layer = paint => spriteLayer(body.width, body.height, paint);
  const shell = layer(c => {
    c.drawImage(body, 0, 0);
    c.drawImage(parts, 0, 0, 190, 183, 235, 234, 190, 183);
  });
  const coverMask = layer(c => {
    c.fillRect(0, 0, body.width, 219);
    c.drawImage(parts, 0, 278, 640, 64, 0, 218, 640, 64);
  });
  function splitCover(composite) {
    return layer(c => {
      c.drawImage(shell, 0, 0);
      c.globalCompositeOperation = composite;
      c.drawImage(coverMask, 0, 0);
    });
  }
  const mount = spriteLayer(114, 90, c => c.drawImage(parts, 196, 0, 114, 90, 0, 0, 114, 90));
  const tongue = spriteLayer(80, 83, c => c.drawImage(parts, 313, 0, 80, 83, 0, 0, 80, 83));
  const underside = spriteLayer(80, 83, c => {
    c.drawImage(tongue, 0, 0);
    c.globalCompositeOperation = "source-atop";
    c.fillStyle = "rgba(107,49,19,.57)";
    c.fillRect(0, 0, 80, 83);
  });
  const mountShade = layer(c => {
    c.shadowColor = "rgba(79,45,21,.54)";
    c.shadowBlur = 9;
    c.shadowOffsetX = -5; c.shadowOffsetY = 4;
    c.drawImage(mount, 274, 244);
    c.globalCompositeOperation = "destination-out";
    c.shadowColor = "transparent";
    c.drawImage(mount, 274, 244);
  });
  const fixed = splitCover("destination-out");
  const fixedContext = fixed.getContext("2d");
  // Beyond the rounded corners the low-alpha fringe belongs to the raised lid.
  // Follow the side walls of the shell so no part of that fringe stays suspended.
  fixedContext.globalCompositeOperation = "destination-out";
  fixedContext.fill(new Path2D("M0 210 H8.5 L6.7 276 L5.6 285 L0 290 Z M640 210 H630.6 L631.8 276 L632.7 285 L640 290 Z"));
  return { fixed, lid:splitCover("destination-in"), mount, tongue, underside, mountShade };
}

export async function loadArt() {
  const entries = await Promise.all(["body", "characters", "mouse", "paw", "box-motion"].map(async name => {
    const image = new Image();
    image.src = new URL("./art/" + name + ".webp", import.meta.url).href;
    await image.decode();
    return [name, image];
  }));
  const art = Object.fromEntries(entries);
  art.box = boxLayers(art.body, art["box-motion"]);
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

function drawRockingHandle(c, sprite, rocking) {
  if (rocking <= 0) { c.drawImage(sprite, 0, 0); return; }
  // Everything below the orange grip, including both metal pedestals, stays on the lid.
  const pivot = 111;
  c.drawImage(sprite, 0, pivot, 640, 520-pivot, 0, pivot, 640, 520-pivot);
  const height = (pivot + .5) * (1 - .16 * rocking);
  c.drawImage(sprite, 0, 0, 640, pivot+.5, 0, pivot+.5-height, 640, height);
}

function drawLatch(c, box, latch, lidScale, pivot) {
  const hinge = 305.5;
  const angle = 1.02 * latch;
  const foreshortening = Math.cos(angle), lift = Math.sin(angle);
  const volume = 4.2 * lift;
  const end = hinge + (378-hinge) * foreshortening + volume;
  const projectedEnd = pivot + (end-pivot) * lidScale;

  // As the flap tips towards the viewer its cast shadow separates from the bottom bevel.
  softShade(c, 327-8*lift, projectedEnd-9+24*lift, 45+14*lift, 22+6*lift, .35-.09*lift);
  c.save();
  c.translate(0, pivot); c.scale(1, lidScale); c.translate(0, -pivot);
  c.drawImage(box.mountShade, 0, 0);
  c.drawImage(box.mount, 274, 244);
  // The fixed hinge casts a small shadow above the tongue even at maximum opening.
  softShade(c, 330, hinge+.5, 37, 4.4+lift, .55);
  c.translate(0, hinge); c.scale(1, foreshortening); c.translate(0, -hinge);
  if (volume > 0) c.drawImage(box.underside, 291, 300+volume/foreshortening);
  c.drawImage(box.tongue, 291, 300);
  c.restore();
}

function drawOpeningBox(c, art, e) {
  const box = art.box;
  const pivot = 127;
  const lidScale = 1 - .105 * e.lid;
  c.drawImage(art["box-motion"], 0, 195, 640, 66, 0, 218, 640, 66);
  c.drawImage(box.fixed, 0, 0);
  c.save(); c.translate(0, pivot); c.scale(1, lidScale); c.translate(0, -pivot);
  drawRockingHandle(c, box.lid, e.handle);
  c.restore();
  drawLatch(c, box, e.latch, lidScale, pivot);
  // Blend only while the flap has moved less than half a source pixel.
  const contact = 1-smooth(e.latch/.105);
  if (contact > 0 && e.lid < .0001) {
    c.save(); c.globalAlpha = contact; drawRockingHandle(c, art.body, e.handle); c.restore();
  }
}

function boxBody(c, art, e) {
  if (e.lid > 0 || e.latch > 0) drawOpeningBox(c, art, e);
  else drawRockingHandle(c, art.body, e.handle);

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

// The painted bear torso includes its original short sleeves. Follow the apron
// side seams so the moving sleeves replace them even with an outstretched arm.
const apronLeft = 'M109 64 C101 91 104 123 111 157 C120 201 87 258 65 301 C43 334 18 369 4 400';
const apronRightEdge = 'C494 369 469 334 447 301 C425 258 392 201 401 157 C408 123 411 91 403 64';
const apronSilhouette = new Path2D(apronLeft+' L0 401 V512 H512 V401 L508 400 '+apronRightEdge+' L512 0 H0 Z');
const apronSeams = new Path2D(apronLeft+' M508 400 '+apronRightEdge);
function drawBearApron(c,sheet) {
  c.save(); c.translate(-106,193); c.scale(213/512,184/512);
  c.clip(apronSilhouette);
  c.drawImage(sheet,512,512,512,512,0,0,512,512);
  c.strokeStyle='#805635'; c.lineWidth=3.2; c.stroke(apronSeams);
  c.restore();
}

function animalHead(c,art,fox,e) {
  const col=fox?0:512;
  if (fox) c.drawImage(art.characters,0,512,512,512,-96,196,193,178);
  else drawBearApron(c,art.characters);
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

// The foreleg keeps its original width. The wrist turns above the mouse,
// leaving just the front toe in contact with the picked button or wheel.
function animalForepaw(length,hem,bend,rotation,mouseReach) {
  // Always lead with the same toe. The ankle turns continuously toward the
  // mouse as the paw travels beyond the number pad.
  const mouseAngle=Math.PI*.43;
  const normalAngle=rotation+Math.PI/2;
  const weight=.32+.68*mouseReach;
  const pressX=(1-weight)*Math.cos(normalAngle)+weight*Math.cos(mouseAngle);
  const pressY=(1-weight)*Math.sin(normalAngle)+weight*Math.sin(mouseAngle);
  const angle=Math.atan2(pressY,pressX)-rotation;
  const dir=point(Math.cos(angle),Math.sin(angle)), normal=point(-dir.y,dir.x);
  const wrist=point(-dir.x*15,length-dir.y*15);
  const p0=point(bend,hem-9),p1=point(bend,hem+(length-hem)*.32);
  const p2=point(wrist.x-dir.x*34,wrist.y-dir.y*34);
  const edgeA=[],edgeB=[];
  for(let i=0;i<=18;i++){
    const t=i/18,u=1-t,half=13+1.5*t;
    const x=u*u*u*p0.x+3*u*u*t*p1.x+3*u*t*t*p2.x+t*t*t*wrist.x;
    const y=u*u*u*p0.y+3*u*u*t*p1.y+3*u*t*t*p2.y+t*t*t*wrist.y;
    const dx=u*u*(p1.x-p0.x)+2*u*t*(p2.x-p1.x)+t*t*(wrist.x-p2.x);
    const dy=u*u*(p1.y-p0.y)+2*u*t*(p2.y-p1.y)+t*t*(wrist.y-p2.y);
    const size=Math.hypot(dx,dy)||1;
    edgeA.push(point(x-half*dy/size,y+half*dx/size));
    edgeB.push(point(x+half*dy/size,y-half*dx/size));
  }
  const cap=(across,forward)=>[wrist.x+normal.x*across+dir.x*forward,wrist.y+normal.y*across+dir.y*forward];
  const outline=new Path2D();
  outline.moveTo(edgeA[0].x,edgeA[0].y);
  for(const p of edgeA.slice(1))outline.lineTo(p.x,p.y);
  outline.bezierCurveTo(...cap(15,6),...cap(10,10),...cap(5,9));
  outline.bezierCurveTo(...cap(5,16),...cap(-3,17),...cap(-5,11));
  outline.bezierCurveTo(...cap(-12,12),...cap(-15,5),...cap(-14.5,0));
  for(const p of edgeB.reverse())outline.lineTo(p.x,p.y);
  outline.closePath();
  const toes=new Path2D();toes.moveTo(...cap(5,9));toes.quadraticCurveTo(...cap(4,7),...cap(4.5,4));
  toes.moveTo(...cap(-5,11));toes.quadraticCurveTo(...cap(-6,8),...cap(-5,6));
  return {outline,toes};
}

function foreleg(c,art,s,m,left) {
  const fox=s.skin==="fox",side=left?-1:1,tip=left?s.left:s.right;
  const root=m.transformPoint(point(side*(fox?67:60),fox?257:247));
  const dx=tip.x-root.x,dy=tip.y-root.y,length=Math.hypot(dx,dy)/.83;
  if(length<1)return;
  const bend=side*clamp((222-length)*.28,5,26),hem=clamp(length*.55,16,86);
  const rotation=Math.atan2(dy,dx)-Math.PI/2;
  const mouseReach=left ? 0 : smooth((tip.x-785)/90);
  const pawShape=animalForepaw(length,hem,bend,rotation,mouseReach);
  c.save();c.translate(root.x,root.y);c.rotate(rotation);c.scale(.83,.83);
  c.lineJoin="round";c.lineCap="round";
  fabric(c,pawShape.outline,art.characters,fox?[226,315,34,30]:[800,287,40,34],[-46,hem-11,92,Math.max(1,length-hem+17)]);
  const sleeve=new Path2D();
  sleeve.moveTo(-19,2);sleeve.bezierCurveTo(-19,-16,17,-18,19,1);
  sleeve.bezierCurveTo(20,hem*.32,bend+18,hem*.72,bend+16,hem);
  sleeve.quadraticCurveTo(bend,hem+6,bend-16,hem);
  sleeve.bezierCurveTo(bend-18,hem*.76,-19,hem*.36,-19,2);sleeve.closePath();
  fabric(c,sleeve,art.characters,fox?[447,853,34,58]:[914,639,57,53],[-48,-18,96,hem+26]);
  c.strokeStyle=fox?"#926637":"#b78b61";c.lineWidth=3;
  c.beginPath();c.moveTo(bend-13,hem-4);c.lineTo(bend+13,hem-4);c.stroke();
  c.lineWidth=1.6;c.strokeStyle="#593727";c.beginPath();
  c.stroke(pawShape.toes);c.restore();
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
