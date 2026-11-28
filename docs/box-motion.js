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

function seatHeight(height) {
  // The nested rims cushion the last part of travel. Angle and speed both reach zero at contact.
  const seat = 0.13;
  if (height >= seat) return height;
  const u = unit(height / seat);
  return seat * u * u * (2 - u);
}

function falling(height, velocity, age) {
  // Preserve upward momentum on interruption while respecting the hinge's upper stop.
  const toStop = Math.max(1e-8, 1 - height);
  const gravity = velocity > 0 ? Math.max(GRAVITY, velocity * velocity / (2 * toStop)) : GRAVITY;
  const impactSpeed = Math.sqrt(velocity * velocity + 2 * gravity * height);
  const landing = (velocity + impactSpeed) / gravity;
  if (age < landing) {
    return {height: unit(height + velocity * age - gravity * age * age / 2),
      velocity: velocity - gravity * age, landing, settle: 0};
  }
  const afterContact = age - landing;
  const t = afterContact / 85;
  const rest = 1 - smooth((afterContact - 390) / 130);
  return {height: 0, velocity: 0, landing, settle: HANDLE_LAG * impactSpeed * (1 + t) * Math.exp(-t) * rest};
}

function hardware(height, velocity, latch, freeSwing) {
  const lid = seatHeight(height);
  return {height, velocity, lid, latch, handle: unit(.32 * lid - HANDLE_LAG * velocity + freeSwing)};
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
    return hardware(smooth(u), 6 * u * (1 - u) / RISE_TIME, latch, 0);
  }
  const age = t - DROP;
  const fall = falling(1, 0, age);
  const latch = 1 - smooth((age - fall.landing - 64) / 250);
  return hardware(fall.height, fall.velocity, latch, fall.settle);
}

export function boxHardware(idle, wakeIdle = 0, wakeAge = Infinity) {
  if (wakeIdle <= REST_DELAY || wakeAge >= 1500) return idleHardware(idle);
  const previous = idleHardware(wakeIdle);
  if (previous.height === 0) {
    return hardware(0, 0, previous.latch * (1 - smooth(wakeAge / 245)),
      previous.handle * (1 - smooth(wakeAge / 360)));
  }
  const fall = falling(previous.height, previous.velocity, wakeAge);
  const latch = previous.latch * (1 - smooth((wakeAge - fall.landing - 45) / 235));
  return hardware(fall.height, fall.velocity, latch, fall.settle);
}

