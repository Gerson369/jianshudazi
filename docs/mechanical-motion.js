// Idle gestures share the pet's seeded schedule. The physical dial and shutter follow real input.
const clamp = (x, lo = 0, hi = 1) => Math.max(lo, Math.min(hi, x));
const smooth = x => { const t = clamp(x); return t * t * (3 - 2 * t); };
function lobe(t, start, span) {
  const x = (t - start) / span;
  return x > 0 && x < 1 ? Math.sin(Math.PI * x) ** 2 : 0;
}

export function partGesture(kind, t, side, strength) {
  let antenna = 0, rock = 0, tune = 0, shutter = 0;
  switch (kind) {
    case 'glance':
      tune = side * .28 * lobe(t, .12, .76);
      rock = side * .29 * lobe(t, .2, .78);
      break;
    case 'lookUp':
      rock = -.74 * lobe(t, .06, .8) + .16 * lobe(t, .75, .25);
      break;
    case 'rockHandle':
      rock = .92 * lobe(t, 0, .46) - .48 * lobe(t, .41, .37) + .16 * lobe(t, .75, .25);
      tune = side * .55 * lobe(t, .07, .85);
      break;
    case 'stretch':
    case 'open':
      antenna = smooth(t / .32) * (1 - smooth((t - .53) / .39));
      rock = -.39 * lobe(t, .08, .61) + .26 * lobe(t, .64, .31);
      tune = side * .64 * lobe(t, .02, .65);
      if (kind === 'open') shutter = lobe(t, .64, .09);
      break;
    case 'typing':
      rock = .24 * lobe(t, 0, .44) - .12 * lobe(t, .38, .48);
      break;
  }
  return {antenna: antenna * strength, rock: rock * strength, tune: tune * strength, shutter};
}

export function createTuningDial() {
  let from = 0, to = 0, started = 0;
  const at = time => from + (to - from) * smooth((time - started) / 150);
  return {
    at,
    turn(steps, time) {
      const target = clamp(to + .31 * steps, -1, 1);
      if (target === to) return;
      from = at(time); to = target; started = time;
    },
    reset() { from = to = started = 0; }
  };
}

export function bodyMotion(gesture, dial, press, reduced) {
  if (reduced) return {antenna: 0, rock: 0, tune: 0, shutter: 0};
  return {antenna: clamp(gesture.antenna), rock: clamp(gesture.rock, -1, 1),
    tune: clamp(dial + gesture.tune, -1, 1), shutter: Math.max(press, clamp(gesture.shutter))};
}
