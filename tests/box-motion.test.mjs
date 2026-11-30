import assert from 'node:assert/strict';
import test from 'node:test';
import { boxHardware } from '../docs/box-motion.js';

function sampleDescent() {
  const frames = [];
  let previous = boxHardware(0);
  for (let ms = 0; ms < 20000; ms += 4) {
    const pose = boxHardware(ms);
    if (pose.height < previous.height) frames.push({ms, pose});
    if (frames.length && pose.height === 0) return frames;
    previous = pose;
  }
  throw new Error('The idle cycle must reach the closed position');
}

test('the final third of the descent slows continuously and arrives before the latch engages', () => {
  const descent = sampleDescent();
  const braking = descent.filter(({pose}) => pose.height <= 1 / 3);
  assert.ok(braking.length > 1);
  for (let i = 1; i < braking.length; i++) {
    const current = braking[i].pose;
    assert.ok(current.velocity <= 0 && current.velocity >= braking[i-1].pose.velocity);
    assert.equal(current.latch, 1);
  }
  const contact = braking.at(-1);
  assert.equal(contact.pose.velocity, 0);
  assert.equal(boxHardware(contact.ms + 40).latch, 1);
  assert.equal(boxHardware(contact.ms + 500).latch, 0);
});

test('input during descent continues the same position, speed and latch timing through contact', () => {
  for (const {ms, pose} of sampleDescent()) {
    if (pose.velocity === 0) continue;
    for (const age of [0, 16, 64, 180, 720]) {
      assert.deepEqual(boxHardware(age, ms, age), boxHardware(ms + age));
    }
  }
});
