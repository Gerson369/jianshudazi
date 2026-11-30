#!/bin/sh
set -eu
release_url=https://github.com/Gerson369/jianshudazi/releases/download/desktop-v1.0.0
app_id=com.gerson369.jianshudazi

die() { printf '%s\n' "$*" >&2; exit 1; }
download() { curl --proto '=https' --tlsv1.2 --fail --silent --show-error --location --retry 2 "$release_url/$1" -o "$work/$1"; }

install_mac() {
    case "$(uname -m)" in arm64|x86_64) ;; *) die '需要 Intel 或 Apple 芯片的 Mac。';; esac
    apps="$HOME/Applications"
    dest="$apps/JianShuDaZi.app"
    mkdir -p "$apps"
    work=$(mktemp -d "$apps/.jianshudazi.XXXXXXXX")
    cleanup_mac() {
        if [ -d "$work/old.app" ] && [ ! -e "$dest" ]; then
            mv "$work/old.app" "$dest" || { printf '保留的旧版在 %s/old.app\n' "$work" >&2; return; }
        fi
        rm -rf "$work"
    }
    trap cleanup_mac EXIT
    trap 'exit 1' HUP INT TERM
    asset=JianShuDaZi-macOS-universal.zip
    verify_download
    /usr/bin/ditto -x -k "$work/$asset" "$work/unpacked"
    new="$work/unpacked/JianShuDaZi.app"
    bundle_id() { /usr/libexec/PlistBuddy -c 'Print CFBundleIdentifier' "$1/Contents/Info.plist"; }
    [ "$(bundle_id "$new")" = "$app_id" ] || die '安装包的应用标识不匹配。'
    /usr/bin/codesign --verify --deep --strict "$new"
    if [ -L "$dest" ]; then die "目标是符号链接，请先检查 $dest"; fi
    if [ -e "$dest" ]; then
        [ "$(bundle_id "$dest")" = "$app_id" ] || die "同名位置已有其他应用，请检查 $dest"
        if cmp -s "$new/Contents/MacOS/JianShuDaZi" "$dest/Contents/MacOS/JianShuDaZi" && cmp -s "$new/Contents/Resources/stage.html" "$dest/Contents/Resources/stage.html" && /usr/bin/codesign --verify --deep --strict "$dest" 2>/dev/null; then
            printf '已安装同一版本：%s\n' "$dest"
            return
        fi
        # The new bundle is on the same volume. Keep the previous copy until replacement succeeds.
        mv "$dest" "$work/old.app"
        if ! mv "$new" "$dest"; then
            if ! mv "$work/old.app" "$dest"; then trap - EXIT; die "请从 $work/old.app 恢复原应用。"; fi
            die '安装失败，已还原原应用。'
        fi
    else
        mv "$new" "$dest"
    fi
    printf '已安装：%s\n可在 Finder 中打开「键鼠搭子」，在系统设置中允许输入监控。\n' "$dest"
}

install_linux() {
    command -v dpkg >/dev/null && command -v apt-get >/dev/null || die '此软件包适用于使用 APT 的 Debian / Ubuntu 系统。'
    [ "$(dpkg --print-architecture)" = amd64 ] || die '此软件包需要 x86-64（amd64）。'
    work=$(mktemp -d)
    trap 'rm -rf "$work"' EXIT
    asset=JianShuDaZi-linux-amd64.deb
    verify_download
    [ "$(dpkg-deb -f "$work/$asset" Package)" = jianshudazi ] || die '软件包名称不匹配。'
    if [ "$(id -u)" -eq 0 ]; then apt-get install -y "$work/$asset"; else sudo apt-get install -y "$work/$asset"; fi
    printf '已安装。请在 X11 桌面的应用菜单中打开「键鼠搭子」。\n'
}

verify_download() {
    download SHA256SUMS
    download "$asset"
    expected=$(awk -v name="$asset" '$2 == name {print $1}' "$work/SHA256SUMS")
    [ "${#expected}" -eq 64 ] || die '未找到完整的文件校验值。'
    if [ "$(uname -s)" = Darwin ]; then actual=$(shasum -a 256 "$work/$asset"); else actual=$(sha256sum "$work/$asset"); fi
    [ "${actual%% *}" = "$expected" ] || die '下载文件未通过校验，请重新安装。'
}

main() {
    case "$(uname -s)" in Darwin) install_mac;; Linux) install_linux;; *) die '此命令用于 macOS 或 Linux。';; esac
}
main
