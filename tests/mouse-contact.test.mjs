import assert from 'node:assert/strict';
import test from 'node:test';
import {buttonPoints, createMouseContact} from '../docs/mouse-contact.js';

test('a second quick click lands and transfers back continuously while the other button stays held', () => {
  for (const [held, tapped] of [[0, 2], [2, 0], [0, 1]]) {
    const pose = createMouseContact();
    const down = {button:held, since:0, end:Infinity, order:1, fromDepth:0};
    const tap = {button:tapped, since:100, end:195, order:2, fromDepth:0};
    pose.sample([down], 0, false);
    const before = pose.sample([down], 100, false);
    const start = pose.sample([down,tap], 100, false);
    assert.deepEqual(start.aim, before.aim);
    assert.equal(start.secondary, before.secondary);
    assert.equal(start.depth, 1);
    assert.equal(start.hit, null);
    assert.equal(pose.sample([down,tap], 162, false).hit, tapped);
    const returning = pose.sample([down,tap], 195, false);
    assert.deepEqual(returning.aim, buttonPoints[tapped]);
    assert.equal(returning.hit, null);
    assert.equal(returning.depth, 1);
    assert.equal(pose.sample([down,tap], 235, false).hit, held);
    pose.reset();
    assert.deepEqual(pose.sample([], 270, false).aim, buttonPoints[0]);
  }
});
