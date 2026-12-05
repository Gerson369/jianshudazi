#!/usr/bin/env bash
set -euo pipefail
here=$(cd -- "$(dirname -- "$0")" && pwd)
out=${1:-"$here/dist"}
version=${KEYBUDDY_VERSION:-1.2.13}
dpkg --validate-version "$version"
[[ $(dpkg --print-architecture) == amd64 ]] || { echo 'Build on amd64.' >&2; exit 2; }
[[ -s "$here/../web/stage.html" ]] || { echo 'Build ports/web/stage.html first.' >&2; exit 2; }
mkdir -p -- "$out"
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
pkg="$tmp/pkg"
mkdir -p "$pkg"/{DEBIAN,usr/bin,usr/share/{applications,jianshudazi,icons/hicolor/96x96/apps}}
read -ra libs <<< "$(pkg-config --cflags --libs gtk+-3.0 webkit2gtk-4.1 xi x11)"
cc "-DBUDDY_VERSION=\"$version\"" -std=c11 -O2 -Wall -Wextra -Werror -Wno-deprecated-declarations "$here/main.c" "$here/physical.c" "${libs[@]}" -o "$pkg/usr/bin/jianshudazi"
install -m 644 "$here/../web/stage.html" "$here/icon.png" "$here/smoke.js" "$pkg/usr/share/jianshudazi/"
install -m 644 "$here/icon.png" "$pkg/usr/share/icons/hicolor/96x96/apps/jianshudazi.png"
install -m 644 "$here/jianshudazi.desktop" "$pkg/usr/share/applications/"
cat >"$pkg/DEBIAN/control" <<EOF
Package: jianshudazi
Version: $version
Section: x11
Priority: optional
Architecture: amd64
Maintainer: Gerson369 <gerson369@users.noreply.github.com>
Depends: libc6, libgtk-3-0, libglib2.0-0, libwebkit2gtk-4.1-0, libjavascriptcoregtk-4.1-0, libx11-6, libxi6
Description: Keyboard and mouse companion for X11 desktops
 A local animated toolbox, fox or bear reacts to the physical keyboard and mouse.
EOF
dpkg-deb --root-owner-group --build "$pkg" "$out/JianShuDaZi-linux-amd64.deb"
