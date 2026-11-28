// The hinge angle is normalized to its modeled travel. Time is in milliseconds.
const REST_DELAY = 4200;
const CYCLE = 16800;
const RELEASE = 10040;
const LIFT = 10400;
const RISE_TIME = 860;
const DROP = 12400;
const GRAVITY = 2 / (490 * 490);
const HANDLE_LAG = 50;

const unit = value => Math.max(0, Math.min(1, value));
const smooth = value => { const t = unit(value); return t * t * (3 - 2 * t); };

function swing(time, start, duration) {
  const t = (time - start) / duration;
  return t > 0 && t < 1 ? Math.sin(Math.PI * t) ** 2 : 0;
}

function falling(height, velocity, age) {
  // Retain upward momentum on wake without lifting beyond the hinge stop.
  const headroom = Math.max(1e-8, 1 - height);
  const gravity = velocity > 0 ? Math.max(GRAVITY, velocity * velocity / (2 * headroom)) : GRAVITY;
  const peak = height + velocity * velocity / (2 * gravity);
  const brakeHeight = Math.min(.36, peak * .45);
  const entrySpeed = Math.sqrt(2 * gravity * (peak - brakeHeight));
  const entryTime = (velocity + entrySpeed) / gravity;
  const brakeTime = 2 * brakeHeight / entrySpeed;
  const landing = entryTime + brakeTime;

  if (age < entryTime) {
    return {height: unit(height + velocity * age - gravity * age * age / 2),
      velocity: velocity - gravity * age, landing};
  }
  if (age >= landing) return {height: 0, velocity: 0, landing};

  // The rim damps the last part of travel. Match entry speed, then slow to rest.
  const u = unit((age - entryTime) / brakeTime);
  const remaining = 1 - u;
  return {height: brakeHeight * remaining ** 3 * (1 + u),
    velocity: -entrySpeed * remaining ** 2 * (1 + 2 * u), landing};
}

function hardware(height, velocity, latch, freeSwing = 0) {
  return {height, velocity, lid: height, latch, handle: unit(.32 * height - HANDLE_LAG * velocity + freeSwing)};
}

function lifting(progress, latch) {
  const height = smooth(progress);
  const speed = 6 * progress * (1 - progress) / RISE_TIME;
  // Ease out of the original nested lip, retaining the established opening pose.
  if (height >= .13) return hardware(height, speed, latch);
  const u = height / .13;
  return hardware(height * u * (2 - u), speed * u * (4 - 3 * u), latch);
}

function idleHardware(idle) {
  const elapsed = idle - REST_DELAY;
  const cycle = Math.floor(elapsed / CYCLE);
  const t = elapsed % CYCLE;
  const rocking = cycle >= 0 && cycle % 3 !== 2
    ? .78 * swing(t, 4590, 780) + .19 * swing(t, 5370, 440) : 0;
  if (cycle < 0 || cycle % 3 !== 0 || t < RELEASE) return hardware(0, 0, 0, rocking);

  if (t < DROP) {
    const latch = smooth((t - RELEASE) / 300);
    const u = unit((t - LIFT) / RISE_TIME);
    return lifting(u, latch);
  }
  const age = t - DROP;
  const fall = falling(1, 0, age);
  const latch = 1 - smooth((age - fall.landing - 64) / 250);
  return hardware(fall.height, fall.velocity, latch);
}

export function boxHardware(idle, wakeIdle = 0, wakeAge = Infinity) {
  if (wakeIdle <= REST_DELAY || wakeAge >= 1500) return idleHardware(idle);
  const previous = idleHardware(wakeIdle);
  // A closing lid is already waking up. Continue its exact descent through contact.
  if (previous.velocity < 0) return idleHardware(wakeIdle + wakeAge);
  if (previous.height === 0) {
    return hardware(0, 0, previous.latch * (1 - smooth(wakeAge / 245)),
      previous.handle * (1 - smooth(wakeAge / 360)));
  }
  const fall = falling(previous.height, previous.velocity, wakeAge);
  const latch = previous.latch * (1 - smooth((wakeAge - fall.landing - 45) / 235));
  return hardware(fall.height, fall.velocity, latch);
}



// A single lid action, from releasing the latch to seating it. The caller selects
// when to start it. An interruption uses the same angle and velocity as the live pose.
export function sampleLidAction(elapsed, interruptedAt = Infinity) {
  if (!Number.isFinite(elapsed) || elapsed < 0 || elapsed >= 5100) return hardware(0, 0, 0);
  const origin = REST_DELAY + RELEASE;
  if (elapsed < interruptedAt) return idleHardware(origin + elapsed);
  const wakeAge = elapsed - interruptedAt;
  return boxHardware(wakeAge, origin + interruptedAt, wakeAge);
}
