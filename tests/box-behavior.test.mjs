import assert from 'node:assert/strict';
import test from 'node:test';
import { createBoxBehavior } from '../docs/box-behavior.js';
import { boxHardware, sampleLidAction } from '../docs/box-motion.js';

function firstOpening(seed) {
  const behavior = createBoxBehavior(seed, 0);
  behavior.reset(0);
  for (let at = behavior.nextDeadline(); at < 65000; at = behavior.nextDeadline()) {
    behavior.advance(at);
    if (behavior.sample(at).lidTime === 0) return {behavior, at};
  }
  throw new Error('No opening within the idle interval');
}

test('session seed and event times determine behavior independent of the drawing frame rate', () => {
  const fixed = createBoxBehavior(42, 0), observed = createBoxBehavior(42, 0);
  for (let t = 0; t < 62000; t += 713) {
    for (let frame = t - 700; frame < t; frame += 17) observed.sample(frame);
    observed.advance(t); fixed.advance(t);
    assert.deepEqual(observed.sample(t), fixed.sample(t));
  }
  assert.notEqual(firstOpening(42).at, firstOpening(2).at);
});

test('idle actions include occasional openings with a meaningful pause between them', () => {
  for (const seed of [0, 2, 42, 110, 0xffffffff]) {
    const brain = createBoxBehavior(seed, 0), starts = [];
    for (let at = brain.nextDeadline(); at < 240000; at = brain.nextDeadline()) {
      brain.advance(at);
      if (brain.sample(at).lidTime === 0) starts.push(at);
    }
    assert.ok(starts.length >= 3);
    for (let n = 1; n < starts.length; n++) assert.ok(starts[n] - starts[n-1] >= 25500);
  }
});

test('a key held down postpones idle actions until release, while the button and wheel react differently', () => {
  const box = createBoxBehavior(5, 0);
  box.input('typing', 30, true);
  assert.ok(box.sample(170).bob > 0);
  box.advance(65000);
  assert.equal(box.sample(65000).lidTime, Infinity);
  box.input(null,65000,false);
  box.input('clicking',65040,true);
  assert.ok(box.sample(65190).handle > 0);
  box.input(null,65210,false);
  box.input('scrolling',66000,false,-1);
  assert.ok(box.sample(66200).lean < 0);
});

test('input interrupts a chosen lid action at its actual angle and continued inputs do not restart closure', () => {
  const {behavior, at} = firstOpening(42);
  for (const offset of [0, 180, 640, 1350, 2060, 2580, 3030]) {
    assert.deepEqual(sampleLidAction(offset), boxHardware(14240 + offset));
  }
  const touch = at + 740;
  const before = behavior.sample(touch);
  behavior.input('typing',touch,true);
  const start = behavior.sample(touch);
  assert.deepEqual(sampleLidAction(start.lidTime,start.interruptedAt),sampleLidAction(before.lidTime));
  behavior.input('typing',touch+210,true);
  behavior.input(null,touch+230,false);
  assert.equal(behavior.sample(touch+380).interruptedAt, 740);
  assert.equal(sampleLidAction(2100,740).lid,0);
  assert.equal(sampleLidAction(Infinity).lid,0);
});
