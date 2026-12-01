// Button order matches PointerEvent.button on the 160 × 111 mouse artwork.
export const buttonPoints = [[92, 67], [89, 30], [135, 55]];
export function mouseSurfacePoint(shell, x, y) {
  return {x:shell.x+shell.w*x/160, y:shell.y+shell.h*y/111};
}

const smooth = value => {
  const t = Math.max(0, Math.min(1, value));
  return t * t * (3 - 2 * t);
};

export function clickDepth(click, now) {
  if (!click) return 0;
  const down = click.fromDepth + (1 - click.fromDepth) * smooth((now - click.since) / 52);
  return down * (1 - smooth((now - click.end) / 100));
}

// A brief second click must reach its own pad before the finger returns to a held button.
export function createMouseContact() {
  let button, from, began;
  function reset() { button = 0; from = buttonPoints[0]; began = -Infinity; }
  reset();
  function aimAt(now) {
    const mix = smooth((now - began) / 40);
    return buttonPoints[button].map((end, i) => from[i] + (end - from[i]) * mix);
  }
  function sample(clicks, now, reduced) {
    let active, last, depth = 0;
    const depths = [0,0,0];
    for (const click of clicks) {
      if (!last || click.order > last.order) last = click;
      const pressing = now < click.end;
      if (pressing && (!active || click.order > active.order)) active = click;
      depths[click.button] = reduced ? Number(pressing) : clickDepth(click, now);
      depth = Math.max(depth, depths[click.button]);
    }
    const selected = active ?? last;
    const next = selected?.button ?? 0;
    if (next !== button) {
      from = aimAt(now); began = now; button = next;
    }
    const aim = reduced ? buttonPoints[button] : aimAt(now);
    const arrived = reduced || now - began >= 40;
    const contact = reduced ? Boolean(active) : clickDepth(selected, now) >= .99;
    const hit = contact && arrived ? button : null;
    return {aim, hit, depths, depth: hit === null ? depth : 1,
      secondary: smooth((aim[0] - buttonPoints[0][0]) / (buttonPoints[2][0] - buttonPoints[0][0]))};
  }
  return {reset, sample};
}
