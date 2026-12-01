import { drawMechanicalBody } from './mechanical-body.js?rev=a898120b';
import { mechanicalPose, mechanicalArm, handWrist, keyboardPads } from './mechanical-pose.js?rev=9a1f53fa';

const TAU = Math.PI * 2;
const profiles = {
  radio: { sockets: [{x: 75.71, y: 329.52}, {x: 560.96, y: 329.02}], hardwareRow: 0, eyes: [280, 363, 305], trim: '#a0ac96' },
  camera: { sockets: [{x: 40.06, y: 324.71}, {x: 600.16, y: 325.01}], hardwareRow: 1, eyes: [242, 402, 239], trim: '#91a6b4' }
};
function ellipse(c, x, y, rx, ry, fill) {
  c.beginPath(); c.ellipse(x, y, rx, ry, 0, 0, TAU);
  c.fillStyle = fill; c.fill();
}
function metal(c, x, y, width, height, radius, color) {
  const g = c.createLinearGradient(x, y, x + width, y + height);
  g.addColorStop(0, '#fff1d8'); g.addColorStop(.3, color);
  g.addColorStop(.72, '#9b8870'); g.addColorStop(1, '#665b4d');
  c.beginPath(); c.roundRect(x, y, width, height, radius);
  c.fillStyle = g; c.fill(); c.strokeStyle = '#756650'; c.lineWidth = .7; c.stroke();
}
function drawRadioTube(c, start, end, light) {
  const highlight = .5 + .23 * light;
  // The baked nose has a 7-unit bore at half body scale.
  const radius = 3.45;
  const metal = c.createLinearGradient(0, -radius, 0, radius);
  metal.addColorStop(0, '#6b695a');
  metal.addColorStop(highlight - .18, '#b2af99');
  metal.addColorStop(highlight, '#e5dfca');
  metal.addColorStop(highlight + .17, '#c6c2ac');
  metal.addColorStop(1, '#636357');
  c.fillStyle = metal;
  c.fillRect(start, -radius, end - start, 2*radius);

  // The grooved rod travels with the distal joint and slides under the sleeve.
  const grooves = new Path2D();
  for (let x = end - 5.5; x >= start - 2; x -= 11) {
    grooves.moveTo(x, -radius); grooves.quadraticCurveTo(x + 1.7, 0, x, radius);
  }
  c.save(); c.beginPath(); c.rect(start, -radius, end - start, 2*radius); c.clip();
  c.strokeStyle = '#635f5080'; c.lineWidth = 1; c.stroke(grooves);
  c.translate(.8, 0);
  c.strokeStyle = '#fffae880'; c.lineWidth = .8; c.stroke(grooves);
  c.restore();
}
function drawCameraExtension(c, start, end) {
  const length = end - start;
  // Rail centres follow the two guide bushes at ±9.7 body units.
  const offset = 4.85, radius = 1.4;
  metal(c, start, -offset-radius, length, 2*radius, radius, '#d9cbb0');
  metal(c, start, offset-radius, length, 2*radius, radius, '#bcb5a6');
  c.strokeStyle = '#576978'; c.lineWidth = 2;
  c.beginPath(); c.moveTo(start, -1);
  c.bezierCurveTo(start + length * .36, -1, start + length * .68, 1, end, 1); c.stroke();
}
function drawHardwareTile(c, atlas, column, row, x, y) {
  c.drawImage(atlas, column * 544, row * 448, 544, 448, x, y, 136, 112);
}
function sleeveFace(c, atlas, row, left) {
  c.save();
  if (left) c.rotate(-Math.PI);
  c.scale(.5,.5);
  drawHardwareTile(c, atlas, left ? 0 : 1, row, left ? -132 : -4, -56);
  c.restore();
}
function drawLink(c, atlas, from, to, profile, leftFacing) {
  const dx = to.x - from.x, dy = to.y - from.y;
  const length = Math.hypot(dx, dy);
  if (length === 0) return;
  const radio = profile.hardwareRow === 0;
  const sleeve = radio ? 46 : 40;
  c.save(); c.translate(from.x, from.y); c.rotate(Math.atan2(dy, dx));
  if (length > sleeve) {
    if (radio) drawRadioTube(c, sleeve - 4, length, (.47 * dy - .83 * dx) / length);
    else drawCameraExtension(c, sleeve - 7, length);
  }
  // The sleeve keeps its original scale; the elbow hides its end when the arm folds.
  c.beginPath(); c.rect(0, -28, length + 1, 56); c.clip();
  // A near-vertical forearm crosses the lit faces smoothly as it folds inward.
  const leftWeight = leftFacing ?? Math.max(0, Math.min(1, .5 - dx / (length * .32)));
  if (leftWeight < 1) sleeveFace(c,atlas,profile.hardwareRow+4,false);
  if (leftWeight > 0) {
    c.globalAlpha *= leftWeight;
    sleeveFace(c,atlas,profile.hardwareRow+4,true);
  }
  c.restore();
}
function drawShoulderLayer(c, atlas, placement, socket, column, row) {
  c.save();
  c.transform(placement.a, placement.b, placement.c, placement.d, placement.e, placement.f);
  drawHardwareTile(c, atlas, column, row, socket.x - 68, socket.y - 56);
  c.restore();
}
function drawJoint(c, atlas, point, profile, column) {
  c.save(); c.translate(point.x,point.y); c.scale(.5,.5);
  drawHardwareTile(c,atlas,column,profile.hardwareRow+6,-68,-56);
  c.restore();
}
function phalanx(c, a, b, radius, color, cylindrical = false) {
  c.save(); c.translate(a.x,a.y); c.rotate(Math.atan2(b.y-a.y,b.x-a.x));
  const length = Math.hypot(b.x-a.x,b.y-a.y);
  if (cylindrical) {
    const g = c.createLinearGradient(0,-radius,0,radius);
    g.addColorStop(0,'#7d7364'); g.addColorStop(.32,'#b5aa96');
    g.addColorStop(.67,color); g.addColorStop(.80,'#ece3d1'); g.addColorStop(1,'#a89a84');
    c.fillStyle=g; c.beginPath(); c.roundRect(-radius,-radius,length+2*radius,2*radius,radius); c.fill();
  } else metal(c,-radius,-radius,length+2*radius,2*radius,radius,color);
  c.restore();
}
function digit(c, x, y, pad, radius, knuckleX, flex, insetPin = false) {
  const root = {x,y}, end = {x:pad.x, y:pad.y-radius};
  const knuckle = {x:knuckleX, y:y+(end.y-y)*(.48-.10*flex)};
  phalanx(c,root,knuckle,radius+.45,'#d3c7af',insetPin);
  if (insetPin) {
    const neck = {x:x+(knuckle.x-x)*.36, y:y+(knuckle.y-y)*.36};
    phalanx(c,root,neck,radius+.5,'#a59d8b');
  }
  phalanx(c,knuckle,end,radius,'#e6dcc8',insetPin);
  ellipse(c,knuckle.x,knuckle.y,radius*.60,radius*.60,'#746e61');
  if (insetPin) ellipse(c,knuckle.x-.15,knuckle.y-.25,radius*.32,radius*.32,'#c6beaa');
}
function mousePalm(c, hand, color) {
  c.save(); c.translate(hand.wrist.x,hand.wrist.y);
  // The wheel sits behind the left button in this perspective.
  for (const index of [1,0,2]) {
    const finger = hand.fingers[index];
    digit(c,finger.root.x,finger.root.y,finger.pad,finger.radius,finger.knuckleX,finger.flex,true);
  }
  c.rotate(hand.tilt*Math.PI/180);
  c.scale(.83,.94);
  const shell=c.createLinearGradient(-8,2,5,20);
  shell.addColorStop(0,'#f3ead8'); shell.addColorStop(.42,'#d5ccb9'); shell.addColorStop(1,'#998d79');
  c.fillStyle=shell; c.strokeStyle='#827765'; c.lineWidth=.65; c.beginPath();
  c.moveTo(-7,2); c.quadraticCurveTo(-11,2,-12,7); c.lineTo(-13,13);
  c.quadraticCurveTo(-14,18,-9,19); c.quadraticCurveTo(0,21,9,19);
  c.quadraticCurveTo(14,18,13,13); c.lineTo(12,7); c.quadraticCurveTo(11,2,7,2);
  c.closePath(); c.fill(); c.stroke();
  c.fillStyle=color; c.beginPath(); c.roundRect(-8,7,16,4.5,2.2); c.fill();
  c.restore();
}
function palm(c, tip, hand, color) {
  if (!hand.left) { mousePalm(c,hand,color); return; }
  const top = -hand.height;
  const {index,middle} = keyboardPads(hand);
  c.save(); c.translate(tip.x,tip.y); c.rotate(hand.tilt * Math.PI / 180);
  const y = top + 16;
  digit(c,-6,y,middle,2.8,middle.x-(1.2+2*hand.flex),hand.flex);
  digit(c,7,y-4,{x:12-2*hand.flex,y:y+9-2*hand.flex},2.9,13+1.8*hand.flex,hand.flex);
  digit(c,3,y,index,3.2,1.2+3*hand.flex,hand.flex);
  metal(c,-11,top+2,22,17,5,'#ded5c2');
  c.fillStyle=color; c.beginPath(); c.roundRect(-7,top+7,14,5,2.2); c.fill();
  c.restore();
}
function matrix(s, e) {
  const pose = mechanicalPose(s.left, e);
  return new DOMMatrix().translate(pose.x, pose.y).rotate(pose.angle).scale(.5).translate(-320, -615);
}
export function drawMechanical(c, art, s, e, motion) {
  const profile = profiles[s.skin], m = matrix(s, e);
  c.save(); c.transform(m.a, m.b, m.c, m.d, m.e, m.f);
  drawMechanicalBody(c, art, s.skin, motion);
  for (const x of profile.eyes.slice(0, 2)) {
    const y = profile.eyes[2];
    c.save(); c.translate(x + e.gaze * 7, y + e.down * 6);
    c.scale(1, Math.max(.06, 1 - .94 * e.blink));
    const g = c.createLinearGradient(-10, -18, 10, 18);
    g.addColorStop(0, '#625445'); g.addColorStop(.4, '#292620'); g.addColorStop(1, '#121610');
    ellipse(c, 0, 0, 15, 25, g); ellipse(c, -4.5, -12, 4, 5.5, '#fff9e8');
    c.restore();
  }
  c.restore();
  const hardware = art['shoulder-hardware'];
  for (const left of [false, true]) {
    const column = left ? 0 : 1;
    const socket = profile.sockets[column];
    const mount = m.transformPoint({x: socket.x + (left ? -34 : 34), y: socket.y});
    const wrist = handWrist(left ? s.left : s.right, left ? s.leftHand : s.rightHand);
    const arm = mechanicalArm(mount, wrist, left);
    drawShoulderLayer(c, hardware, m, socket, column, profile.hardwareRow);
    drawLink(c,hardware,arm.root,arm.elbow,profile,left ? 1 : 0);
    drawShoulderLayer(c, hardware, m, socket, column, profile.hardwareRow + 2);
    drawLink(c,hardware,arm.elbow,arm.wrist,profile);
    drawJoint(c,hardware,arm.elbow,profile,0);
  }
}
export function drawMechanicalHands(c, art, s) {
  const profile = profiles[s.skin];
  for (const left of [false,true]) {
    const tip = left ? s.left : s.right, hand = left ? s.leftHand : s.rightHand;
    palm(c,tip,hand,profile.trim);
    drawJoint(c,art['shoulder-hardware'],handWrist(tip,hand),profile,1);
  }
}
