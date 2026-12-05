export const updatePoint=(p,q,k)=>({x:p.x+(q.x-p.x)*k,y:p.y+(q.y-p.y)*k});
export function followHand(hand, target, restingBlend, elapsed, pressingKey) {
  if (restingBlend === 1) return target;
  if (!pressingKey) return updatePoint(hand, target, restingBlend);
  const distance = Math.hypot(target.x - hand.x, target.y - hand.y);
  if (distance === 0) return target;
  // This distance-based ease reaches the exact tip coordinate in finitely many frames.
  const travelTime = 70 * Math.cbrt(distance / 750);
  if (elapsed >= travelTime) return target;
  const remaining = 1 - elapsed / travelTime;
  return updatePoint(hand, target, 1 - remaining ** 3);
}

export const modifierKey = code => /^(Control|Alt|Meta|Shift)(Left|Right)$/.test(code);
export const contactHoldMs = 65;

export function typingTarget(notes) {
  // Finish pending letters in input order. One hand handles the letter first in Ctrl/C or Shift/A.
  let pending, modifier;
  for (const note of notes) {
    if (note.contactAt !== null) continue;
    if (modifierKey(note.cap.code)) modifier = note;
    else pending = note;
  }
  return pending ?? modifier ?? notes.find(note => note.sources.size) ?? notes[0];
}

export function advanceTip(hand, note, rest, blend, dt, now) {
  if (!note) return followHand(hand, rest, blend, dt, false);
  const tip = followHand(hand, note.pos, blend, Math.min(dt,Math.max(0,now-note.began)), true);
  if (tip === note.pos && note.contactAt === null) {
    note.contactAt = now;
    if (!note.sources.size) note.end = now + contactHoldMs;
  }
  return tip;
}
