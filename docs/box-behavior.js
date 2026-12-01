import {partGesture} from './mechanical-motion.js?rev=a1f194fe';

const neutral = () => ({look:0, lift:0, handle:0, bob:0, lean:0, tune:0, antenna:0, rock:0, shutter:0});
const idleActions = ['glance', 'lookUp', 'rockHandle', 'stretch', 'open'];
const durations = {glance: 1900, lookUp: 1650, rockHandle: 1220, stretch: 2050, open: 3650,
  typing: 600, tracking: 840, clicking: 460, scrolling: 650};

function seededRandom(seed) {
  let state = seed >>> 0;
  return () => {
    state = (Math.imul(state, 1664525) + 1013904223) >>> 0;
    return state / 4294967296;
  };
}

function pulse(time, start, length) {
  const t = (time - start) / length;
  return t > 0 && t < 1 ? Math.sin(Math.PI * t) ** 2 : 0;
}

function gesturePose(gesture, now) {
  const pose = neutral();
  if (!gesture) return pose;
  const t = (now - gesture.start) / gesture.duration;
  const beat = pulse(t, 0, 1) * gesture.strength;
  switch (gesture.kind) {
    case 'glance':
      pose.look = gesture.side * beat * .85;
      pose.lean = gesture.side * pulse(t, .08, .89) * .8;
      break;
    case 'lookUp':
      pose.lift = beat;
      break;
    case 'rockHandle':
      pose.handle = gesture.strength * (.77 * pulse(t, 0, .64) + .2 * pulse(t, .62, .37));
      break;
    case 'stretch':
      pose.bob = -2.9 * beat;
      pose.lean = gesture.side * beat * 1.2;
      break;
    case 'open':
      pose.lift = .28 * pulse(t, .04, .36);
      break;
    case 'typing':
      pose.bob = beat * 1.4;
      pose.lean = gesture.side * beat * .42;
      break;
    case 'tracking':
      pose.lift = beat * .18;
      break;
    case 'clicking':
      pose.handle = beat * .13;
      pose.bob = beat * 1.2;
      break;
    case 'scrolling':
      pose.lean = gesture.side * beat * .85;
      pose.bob = gesture.side * beat * .65;
      break;
  }
  return Object.assign(pose, partGesture(gesture.kind, t, gesture.side, gesture.strength));
}

// All decisions occur at an input or a scheduled deadline. Rendering may sample the
// timeline at any frame rate without consuming randomness or changing the next pose.
export function createBoxBehavior(seed, startTime = 0) {
  const random = seededRandom(seed);
  const between = (a, b) => a + (b - a) * random();
  let gesture, fading, blinkAt, nextBlink, doubleBlink, idleAt, idleDelay;
  let lastIdle = null, sinceOpening = 0, openAllowed = startTime + 6500;
  let openStart, interruptedAt, nextReaction, previousInput;

  function reset(now) {
    gesture = fading = null;
    blinkAt = openStart = -Infinity;
    interruptedAt = nextReaction = Infinity;
    previousInput = null;
    doubleBlink = false;
    nextBlink = now + between(2400, 5100);
    idleDelay = between(2600, 4400);
    idleAt = now + idleDelay;
  }
  reset(startTime);

  function chooseGesture(kind, now, side = random() < .5 ? -1 : 1) {
    const duration = durations[kind] * (kind === 'open' ? 1 : between(.83, 1.17));
    return {kind, start: now, duration, strength: between(.78, 1), side};
  }

  function chooseIdle(now) {
    const canOpen = now >= openAllowed && sinceOpening >= 2;
    const options = idleActions.filter(kind => kind !== lastIdle && (kind !== 'open' || canOpen));
    const kind = canOpen && sinceOpening >= 5 ? 'open' : options[Math.floor(random() * options.length)];
    gesture = chooseGesture(kind, now);
    lastIdle = kind;
    previousInput = fading = null;
    if (kind === 'open') {
      openStart = now;
      interruptedAt = Infinity;
      openAllowed = now + between(25500, 35000);
      sinceOpening = 0;
    } else {
      sinceOpening++;
    }
    idleAt = now + gesture.duration + between(1600, 4100);
  }

  function nextDeadline() { return Math.min(idleAt, nextBlink); }

  function advance(now) {
    while (nextDeadline() <= now) {
      if (nextBlink <= idleAt) {
        blinkAt = nextBlink;
        doubleBlink = random() < .16;
        nextBlink += between(2850, 6550);
      } else {
        chooseIdle(idleAt);
      }
    }
  }

  function movement(now) {
    const result = gesturePose(gesture, now);
    const age = fading ? now - fading.start : Infinity;
    if (age >= 0 && age < 190) {
      const u = age / 190;
      const remaining = 1 - u * u * (3 - 2 * u);
      for (const key of Object.keys(result)) result[key] += fading.pose[key] * remaining;
    }
    return result;
  }

  function input(kind, now, held, direction = 1) {
    advance(now);
    if (now - openStart < durations.open && interruptedAt === Infinity) interruptedAt = now - openStart;
    const leavingIdle = gesture && idleActions.includes(gesture.kind);
    if (leavingIdle) {
      fading = {start: now, pose: movement(now)};
      gesture = null;
      idleDelay = between(2400, 4500);
    }
    idleAt = held ? Infinity : now + idleDelay;
    if (!kind) return;
    const urgent = kind !== previousInput && (kind === 'typing' || kind === 'clicking' || kind === 'scrolling');
    if (previousInput !== null && now < nextReaction && !urgent) return;
    fading = {start: now, pose: movement(now)};
    gesture = chooseGesture(kind, now, kind === 'scrolling' ? Math.sign(direction) : undefined);
    previousInput = kind;
    nextReaction = now + gesture.duration + between(450, kind === 'typing' ? 1150 : 1800);
  }

  function sample(now) {
    const pose = movement(now);
    const age = now - blinkAt;
    const blink = pulse(age, 0, 210) + (doubleBlink ? pulse(age, 325, 165) : 0);
    return {...pose, blink, lidTime: now - openStart, interruptedAt};
  }
  return {advance, input, sample, nextDeadline, reset};
}
