#!/usr/bin/env bash
set -euo pipefail
output=$(cd "$1" && pwd)
root=$(cd "$(dirname "$0")/.." && pwd)
installer="$root/docs/install.sh"
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
mkdir -p "$scratch/bin" "$scratch/home"
if [[ "$(uname -s)" == Darwin ]]; then
    package=JianShuDaZi-macOS-universal.zip
    (cd "$output" && shasum -a 256 "$package") > "$scratch/SHA256SUMS"
else
    package=JianShuDaZi-linux-amd64.deb
    (cd "$output" && sha256sum "$package") > "$scratch/SHA256SUMS"
fi
# Supply the actual locally-built package in place of a release which does not exist yet.
cat > "$scratch/bin/curl" <<'SH'
#!/bin/sh
set -eu
while [ "$1" != -o ]; do url=$1; shift; done
case "$url" in
  https://github.com/Gerson369/jianshudazi/releases/download/*/SHA256SUMS) cp "$TEST_SUMS" "$2";;
  https://github.com/Gerson369/jianshudazi/releases/download/*/"$TEST_ASSET") cp "$TEST_OUTPUT/$TEST_ASSET" "$2";;
  *) exit 2;;
esac
SH
chmod +x "$scratch/bin/curl"
export TEST_OUTPUT="$output" TEST_ASSET="$package" TEST_SUMS="$scratch/SHA256SUMS"
export HOME="$scratch/home" PATH="$scratch/bin:$PATH"
sh "$installer"
sh "$installer"
if [[ "$(uname -s)" == Darwin ]]; then
    test -x "$HOME/Applications/JianShuDaZi.app/Contents/MacOS/JianShuDaZi"
else
    dpkg-query -W -f='${Status}' jianshudazi | grep -q 'install ok installed'
fi
printf '%064d  %s\n' 0 "$package" > "$TEST_SUMS"
if sh "$installer"; then echo 'Corrupt checksum accepted' >&2; exit 1; fi
