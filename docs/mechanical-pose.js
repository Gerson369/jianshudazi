import {buttonPoints, mouseSurfacePoint} from './mouse-contact.js?rev=c47396a1';

// All coordinates are in the existing 1000 x 540 scene, with fingertip as the contact anchor.
export function mechanicalPose(left, expression) {
  const reach = Math.max(-1, Math.min(1, (left.x - 240) / 500));
  return { x: 465 + 10 * reach, y: 328 - 2 * expression.lift + (expression.bob ?? 0),
    angle: 1.2 * reach - .8 * expression.gaze + (expression.lean ?? 0) };
}

// The active finger pad is the origin. Both the arm and the palm use this wrist pivot.
const limit = (value, low, high) => Math.max(low, Math.min(high, value));
export function keyboardHand(dx, dy, contactAge) {
  const extension = limit(Math.hypot(dx, dy) / 85, 0, 1);
  const pulse = contactAge >= 0 && contactAge < 65 ? Math.sin(Math.PI * contactAge / 65) ** 2 : 0;
  return { left: true, tilt: 6 - 18 * limit(dx / 290, -1, 1) - 4 * extension + 4 * pulse,
    height: 31 + 5 * extension - 3 * pulse, flex: .7 - .55 * extension + .65 * pulse };
}
export function mouseHand(shell, depths, wheel, travel) {
  const contacts = buttonPoints.map(([x,y], i) => {
    const grip = i === 1 ? wheel.grip : 0;
    const press = limit(depths[i]/.99,0,1);
    // A pressed middle button keeps its tip on the axle; releasing it resumes the stroke.
    const stroke = grip*(1-press);
    const point = mouseSurfacePoint(shell,x+stroke*wheel.x,y+stroke*wheel.y);
    return {...point,weight:Math.max(press,limit(grip/.99,0,1))};
  });

  // Move the palm to the working pad. Only simultaneous contacts need to span the shell.
  const sum = contacts.reduce((total,pad) => total + pad.weight,0);
  const rest = Math.max(0,1-sum), total = Math.max(1,sum);
  const restPoint = mouseSurfacePoint(shell,85,38);
  const wrist = {x:restPoint.x*rest, y:(restPoint.y-31)*rest};
  contacts.forEach((p,i) => {
    wrist.x += (p.x-(i-1)*6.5)*p.weight;
    wrist.y += (p.y-30)*p.weight;
  });
  wrist.x /= total;
  const centerY = wrist.y / total;
  wrist.y = Math.min(centerY,...contacts.map(p => centerY + Math.min(0,p.y-24-centerY)*p.weight));

  const tilt = -8-3*travel, angle = tilt*Math.PI/180;
  const cos = Math.cos(angle), sin = Math.sin(angle);
  const fingers = contacts.map((p,i) => {
    const side = i-1, flex = 1-p.weight;
    const foldedX = side*7, foldedY = i===1 ? 23.5 : 21;
    const pad = {x:foldedX+(p.x-wrist.x-foldedX)*p.weight,
      y:foldedY+(p.y-wrist.y-foldedY)*p.weight};
    const root = {x:side*6.5*cos-13*sin, y:side*6.5*sin+13*cos};
    return {root,pad,flex,radius:i===1 ? 2.5 : 2.7,
      knuckleX:(root.x+pad.x)*.5 + side*(.9+1.2*flex)};
  });
  return {left:false,wrist,tilt,fingers};
}
export function handWrist(tip, hand) {
  if (!hand.left) return hand.wrist;
  const angle = hand.tilt * Math.PI / 180;
  return {x: tip.x + Math.sin(angle)*hand.height, y: tip.y - Math.cos(angle)*hand.height};
}
export function keyboardPads(hand) {
  return {index:{x:0, y:0}, middle:{x:-9, y:-(7 + 5*hand.flex)}};
}

export function mechanicalArm(root, wrist, left) {
  const dx = wrist.x - root.x, dy = wrist.y - root.y;
  const length = Math.hypot(dx, dy);
  const bend = Math.min(48, length * .24);
  const side = left ? -1 : 1;
  // Limit inward travel at the shoulder while the forearm reaches across the keyboard.
  const outward = side * dx;
  const outreach = outward >= 0 ? outward : outward / (1 - outward / Math.max(1, bend));
  // The steady mouse grip keeps its elbow closer to the shoulder than a reaching keyboard hand.
  const elbowReach = left ? bend + .48 * outreach : .55 * bend + .41 * outreach;
  const elbow = {x: root.x + side * elbowReach, y: root.y + dy * .48 - bend * .66};
  return {root, elbow, wrist};
}
