#!/usr/bin/env bash
set -euo pipefail
if [[ "${1:-}" != --display ]]; then
  exec dbus-run-session -- xvfb-run -a -s '-screen 0 1280x800x24' bash "$0" --display
fi
export XDG_SESSION_TYPE=x11 LIBGL_ALWAYS_SOFTWARE=1
export XDG_CONFIG_HOME
XDG_CONFIG_HOME=$(mktemp -d)
unset WAYLAND_DISPLAY
if XDG_SESSION_TYPE=wayland jianshudazi --smoke; then echo 'Expected explicit Wayland rejection' >&2; exit 1; else [[ $? == 2 ]]; fi
jianshudazi --smoke &
app=$!
trap 'kill "$app" 2>/dev/null || true; wait "$app" 2>/dev/null || true; rm -rf -- "$XDG_CONFIG_HOME"' EXIT
wait_title() {
  for ((i=0;i<180;i++)); do
    if xdotool search --onlyvisible --name "^$1$" >/dev/null; then return 0; fi
    if ! kill -0 "$app" 2>/dev/null; then echo 'Pet process exited' >&2; return 1; fi
    sleep .15
  done
  echo "Timed out waiting for $1; current windows:" >&2
  xwininfo -root -tree >&2 || true
  return 1
}
wait_title keybuddy-smoke-layout-linux
window=$(xdotool search --onlyvisible --name '^keybuddy-smoke-layout-linux$' | head -n 1)
xdotool mousemove --window "$window" 140 100 click 3
sleep .2
# First actionable row is the keyboard menu; the last family is macOS.
xdotool key Home Right End Right End Return
wait_title keybuddy-smoke-layout-macos-tkl
[[ $(cat "$XDG_CONFIG_HOME/jianshudazi/keyboard-template") == macos-tkl ]]
kill "$app"
wait "$app" || true
jianshudazi --smoke &
app=$!
wait_title keybuddy-smoke-layout-macos-tkl
xdotool mousemove 770 460
xdotool keydown space
sleep .7
xdotool keyup space
xdotool click 1 click 3 click 4 click 5
wait_title keybuddy-smoke-passed
echo 'PASS: native Linux default, right-click Mac compact choice survives relaunch, actual X11 key press/release, painted spacebar, mouse movement/buttons, wheel in both directions.'
