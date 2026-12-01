import assert from 'node:assert/strict';
import test from 'node:test';
import {partGesture, bodyMotion, createTuningDial} from '../docs/mechanical-motion.js';
import {createBoxBehavior} from '../docs/box-behavior.js';

test('the tuning dial reverses from its current angle and rests at the new detent', () => {
  const dial = createTuningDial();
  dial.turn(8, 5);
  assert.equal(dial.at(155), 1);
  dial.turn(-1, 200);
  const halfway = dial.at(275);
  assert.ok(halfway > .69 && halfway < 1);
  dial.turn(-1, 275);
  assert.equal(dial.at(275), halfway);
  assert.ok(Math.abs(dial.at(5000) - .38) < 1e-10);
  dial.reset(); assert.equal(dial.at(6000), 0);
});

test('antenna seats, tilts both ways, and blends from the interrupted height', () => {
  const full = partGesture('stretch', .44, 1, 1);
  assert.equal(full.antenna, 1);
  assert.equal(partGesture('stretch', 1, 1, 1).antenna, 0);
  assert.ok(partGesture('rockHandle', .23, 1, 1).rock > .8);
  assert.ok(partGesture('rockHandle', .60, 1, 1).rock < -.4);
  const behavior = createBoxBehavior(42);
  let ms=0;
  for (; ms<60000; ms+=17) { behavior.advance(ms); if (behavior.sample(ms).antenna > .6) break; }
  assert.ok(ms < 60000);
  const before=behavior.sample(ms).antenna;
  behavior.input('typing', ms,true);
  assert.equal(behavior.sample(ms).antenna,before);
  assert.equal(behavior.sample(ms+191).antenna,0);
});

test('primary shutter and idle photography are independent of the tuning dial', () => {
  const idle=partGesture('open',.685,-1,.85);
  assert.ok(idle.shutter>.99);
  const rest=partGesture(null,0,1,1);
  assert.deepEqual(bodyMotion(rest,.44,.8,false),{tune:.44,rock:0,antenna:0,shutter:.8});
  assert.deepEqual(bodyMotion(idle,.44,1,true),rest);
});
