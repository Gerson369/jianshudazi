import assert from 'node:assert/strict';
import test from 'node:test';
import { mechanicalArm, handWrist, keyboardHand, mouseHand, keyboardPads } from '../docs/mechanical-pose.js';

test('each upper arm leaves its socket on the outside even when reaching past the opposite shoulder', () => {
  for (const left of [true, false]) {
    const mount = { x: left ? 320 : 630, y: 180 };
    const side = left ? -1 : 1;
    for (const x of [0, 320, 500, 630, 1000]) {
      const tip = { x, y: 455 };
      const wrist = handWrist(tip, keyboardHand(x - 240,100,-1));
      const { elbow } = mechanicalArm(mount, wrist, left);
      assert.ok(side * (elbow.x - mount.x) > 0);
      assert.ok(wrist.y < tip.y);
    }
  }
});

test('the mouse forearm stays supported as the wrist travels over the shell', () => {
  const root = {x:602, y:185};
  for (const wrist of [{x:868, y:390}, {x:881, y:406}, {x:900, y:414}]) {
    const {elbow} = mechanicalArm(root, wrist, false);
    const angle = Math.atan2(wrist.y - elbow.y, wrist.x - elbow.x) * 180 / Math.PI;
    assert.ok(angle > 35 && angle < 50);
    assert.ok(root.y < elbow.y && elbow.y < wrist.y);
  }
});

test('the keyboard finger lands first and its neighbors curl', () => {
  const key = keyboardHand(90,120,28), rest = keyboardHand(0,0,-1);
  assert.deepEqual(keyboardPads(key).index, {x:0, y:0});
  assert.notEqual(key.tilt,rest.tilt);
  assert.notEqual(keyboardPads(key).middle.y,keyboardPads(rest).middle.y);
});

// These reference marks are measured on the toolbox mouse artwork, in DOM button order.
const toolboxContacts = [[92,67],[89,30],[135,55]];

test('working fingers land on the toolbox artwork marks and resting fingers curl', () => {
  for (const shell of [{x:704,y:314,w:94,h:60}, {x:872,y:391,w:155.1,h:107.25}]) {
    for (const x of [-15,0,15]) for (const grip of [0,.5,1]) {
      const wheel = {grip,x,y:13};
      for (const depths of [[0,0,0],[1,0,0],[0,1,0],[0,0,1],[1,0,1],[1,1,1],[0,.5,0],[.5,.5,.5]]) {
        const hand = mouseHand(shell,depths,wheel,-.6);
        hand.fingers.forEach(({pad},i) => {
          const middle = i===1;
          const working = Math.max(depths[i],middle ? grip : 0);
          if (!working) {
            assert.equal(pad.x,(i-1)*7);
            assert.equal(pad.y,middle ? 23.5 : 21);
          } else if (working===1) {
            const [bx,by] = toolboxContacts[i];
            const roll = middle ? grip*(1-Math.min(1,depths[i]/.99)) : 0;
            const px = shell.x+(bx+x*roll)*shell.w/160;
            const py = shell.y+(by+13*roll)*shell.h/111;
            assert.ok(Math.hypot(pad.x+hand.wrist.x-px,pad.y+hand.wrist.y-py) < 1e-9);
            if (depths.filter(Boolean).length===1 && !grip) assert.equal(pad.y,30);
          }
        });
      }
    }
  }
});
