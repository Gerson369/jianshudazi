#!/bin/bash
set -euo pipefail

base="$(cd "$(dirname "$0")" && pwd)"
destination="${1:-$base/out}"
version="${KEYBUDDY_VERSION:-1.2.11}"
if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    echo 'KEYBUDDY_VERSION must be a three-part numeric version' >&2
    exit 2
fi
stage="$base/../web/stage.html"
[[ -s "$stage" ]] || { echo "Missing offline stage: $stage" >&2; exit 1; }
mkdir -p "$destination"
destination="$(cd "$destination" && pwd)"
scratch="$(mktemp -d "${TMPDIR:-/tmp}/keybuddy-mac.XXXXXXXX")"
trap 'rm -rf "$scratch"' EXIT
bundle="$scratch/JianShuDaZi.app"
mkdir -p "$bundle/Contents/MacOS" "$bundle/Contents/Resources"
cp "$stage" "$bundle/Contents/Resources/stage.html"
cp "$base/Info.plist" "$bundle/Contents/Info.plist"
/usr/libexec/PlistBuddy -c "Set :CFBundleShortVersionString $version" "$bundle/Contents/Info.plist"
/usr/libexec/PlistBuddy -c "Set :CFBundleVersion $version" "$bundle/Contents/Info.plist"

# One app and one bundle identifier preserve the menu, preferences and permission identity on both architectures.
for arch in arm64 x86_64; do
    xcrun --sdk macosx swiftc -O -swift-version 5 -target "$arch-apple-macos12.0" \
        -sdk "$(xcrun --sdk macosx --show-sdk-path)" "$base/main.swift" "$base/InputMonitor.swift" \
        -framework Cocoa -framework WebKit -framework CoreGraphics -o "$scratch/buddy-$arch"
done
binary="$bundle/Contents/MacOS/JianShuDaZi"
xcrun lipo -create "$scratch/buddy-arm64" "$scratch/buddy-x86_64" -output "$binary"
xcrun lipo "$binary" -verify_arch arm64 x86_64
plutil -lint "$bundle/Contents/Info.plist"
codesign --force --sign - --identifier com.gerson369.jianshudazi "$bundle"
codesign --verify --strict "$bundle"
ditto -c -k --sequesterRsrc --keepParent "$bundle" "$scratch/JianShuDaZi-macOS-universal.zip"
ditto "$bundle" "$destination/JianShuDaZi.app"
mv -f "$scratch/JianShuDaZi-macOS-universal.zip" "$destination/JianShuDaZi-macOS-universal.zip"
printf '%s\n' "$destination/JianShuDaZi-macOS-universal.zip"
