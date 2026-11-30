import assert from 'node:assert/strict';
import test from 'node:test';
import {advanceTip, typingTarget} from '../docs/key-contact.js';

function strike(code, x=300, y=489) {
  return {cap:{code}, pos:{x,y}, sources:new Set(), contactAt:null, began:0, end:Infinity};
}

test('even a short released tap lights on the arrival frame and stays visible', () => {
  const note=strike('Space');
  const rest={x:240,y:316};
  let tip=rest;
  for(let now=0;now<=100;now+=10) {
    tip=advanceTip(tip,note,rest,.4,10,now);
    if(note.contactAt===null) {
      assert.notDeepEqual(tip,note.pos);
    } else {
      assert.deepEqual(tip,note.pos);
      assert.ok(now>0 && now<90);
      assert.equal(note.end,now+65);
      return;
    }
  }
  assert.fail('released key never lit');
});

test('a delayed first frame lands a short tap, and reduced motion lands immediately', () => {
  for (const [blend,dt,now] of [[.5,80,190],[1,1,0]]) {
    const note=strike('Space'),rest={x:240,y:316};
    assert.deepEqual(advanceTip(rest,note,rest,blend,dt,now),note.pos);
    assert.equal(note.contactAt,now);
  }
});

test('letter leads its chord; pending letters are served oldest first', () => {
  const ctrl=strike('ControlLeft'),v=strike('KeyV'),a=strike('KeyA');
  ctrl.sources.add('keyboard');
  assert.equal(typingTarget([v,a,ctrl]),a);
  a.contactAt=16;
  assert.equal(typingTarget([v,a,ctrl]),v);
  v.contactAt=32;
  assert.equal(typingTarget([v,a,ctrl]),ctrl);
  ctrl.contactAt=48;
  assert.equal(typingTarget([v,a,ctrl]),ctrl);
  assert.equal(typingTarget([]),undefined);
});