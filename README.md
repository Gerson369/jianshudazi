# 键鼠搭子

一个跟着你敲键盘、用鼠标的桌宠，支持 Windows、macOS 和 Linux（X11）。工具箱一手敲键、一手握鼠标，指尖碰到键帽时，键帽才下沉、亮起。只动鼠标时，它会看向鼠标。键鼠一起用时，目光优先留在键盘上。

[![工具箱搭子、全尺寸键盘和右侧鼠标，点击在线试玩](docs/poster.webp)](https://gerson369.github.io/jianshudazi/)

**[打开在线体验](https://gerson369.github.io/jianshudazi/)**

**[下载 v1.2.14 · Windows x64](https://github.com/Gerson369/jianshudazi/releases/download/v1.2.14/JianShuDaZi-v1.2.14-windows-x64.zip)** · [安装 macOS / Linux 桌面版](https://gerson369.github.io/jianshudazi/#install-desktop) · [版本记录](CHANGELOG.md)

**形象**　工具箱会松扣开盖，收音机会伸缩天线，小相机会按快门。三个机械搭子都能跟着你敲键、点鼠标。赤狐和奶油熊作为「半成品」提供试用。

三个系统共用同一个发布版本。键盘模板初次使用时跟随本机，之后可以在桌宠的「键盘模板」里跨系统选择全尺寸或无数字区布局。Windows 上也能选用带 ⌘、⌥ 的 Mac 键盘。改动只影响桌宠显示和指尖落点，电脑本身的快捷键照常使用。

[![机械八爪鱼皮肤、全尺寸键盘和鼠标，点击观看实录](docs/octopus-demo.webp)](https://gerson369.github.io/jianshudazi/#mechanical-octopus)

Windows 版多了一只机械八爪鱼。敲键时它伸爪跟着按，键帽会浮起来，打得快时八只爪会一起忙。把它拖到屏幕另一侧，键盘和鼠标照样留在原位。停手后它会换表情、转圈或打哈欠。[在线切换到机械八爪鱼](https://gerson369.github.io/jianshudazi/?skin=octopus#play) · [看 Windows 实录](https://gerson369.github.io/jianshudazi/#mechanical-octopus)

## Windows 使用方法

1. 解压下载包，双击里面的 **键鼠搭子.exe**。
2. 右键 Windows 通知区域里的「键鼠搭子」图标，打开 **桌宠设置**，点顶部预览下方的小图标试换形象。选好键盘平台、模板和尺寸后点「保存」。尺寸可选「标准联动」或「独立调节」。
3. 试着慢慢滚一格鼠标滚轮。上滚时指尖从滚轮下沿往上拨，下滚时从上沿往下拨。停下来时，指尖会抬离滚轮。

[Windows 设置页实拍](docs/settings-window.png) · [托盘右键菜单实拍](docs/tray-menu.png)

![键鼠搭子实装演示：键盘输入、鼠标左右键、滚轮上下拨动和待机动作](assets/demo.gif)

首次运行后，键鼠搭子默认随 Windows 登录启动。右键托盘图标进入「桌宠设置」，取消勾选「开机自动启动」并保存，即可改为手动打开。

## macOS 和 Linux 安装

这两个版本使用各自的系统菜单。macOS 点菜单栏里的搭子图标，Linux 右键点击桌宠，都可以换形象和键盘模板。

在终端运行以下命令，安装程序会识别系统并校验安装包。再次运行同一条命令即可更新。

```sh
curl -fsSL https://gerson369.github.io/jianshudazi/install.sh | sh
```

| 系统 | 使用说明 | 直接下载 v1.2.14 |
| --- | --- | --- |
| macOS 13.5 及以上，Intel 或 Apple 芯片 | 应用未经 Apple 公证。首次打开若被系统拦截，核对来源后，可在「系统设置 → 隐私与安全性」批准打开；在「输入监控」允许键鼠搭子后，重新打开应用。 | [macOS 通用 ZIP](https://github.com/Gerson369/jianshudazi/releases/download/v1.2.14/JianShuDaZi-macOS-universal.zip) |
| Ubuntu 22.04 及以上或 Debian 12，amd64 | 使用 X11 桌面会话。Wayland 用户请注销，在登录界面选择 Xorg 或 X11 会话。 | [Linux DEB](https://github.com/Gerson369/jianshudazi/releases/download/v1.2.14/JianShuDaZi-linux-amd64.deb) |

## 直播与隐私

直播时，可以把桌宠拖到画面一角，让观众看见你敲了哪个键、什么时候拨了滚轮。在 Windows 版需要临时收起时，右键托盘图标即可暂停联动或隐藏桌宠。

桌宠在本机把键位和鼠标动作映射到动画，断网也能用。它不会读取聊天框或文档里的文字，也不会保存或上传输入记录。Windows 版自动更新会连接 GitHub，可在桌宠设置里关闭。

## 软件更新

从 Windows v1.2.10 起，桌宠默认会检查正式版。右键托盘图标可以「检查更新」，v1.2.13 起同一菜单项会显示检查、下载和更新结果。新版通过校验后，便携版会在可写的目录里替换当前运行的程序，并从原位置重开。可以在「桌宠设置」里关闭自动更新。使用 v1.2.9 或更早版本的用户，请先从托盘退出，再用本页的免安装包替换原程序一次。

## 版本记录

Windows 更新日志从独立版 v1.0.0 开始。每个版本都列出了对应的问题和改动，包括键盘布局、左右手衔接、视线、扣子投影和滚轮动作的历次调整。[逐版查看](CHANGELOG.md)

## 嵌入网页

把下面这一行放到网页里即可嵌入互动区。点一下互动区，再敲键、点鼠标或拨动滚轮。

```html
<iframe src="https://gerson369.github.io/jianshudazi/?embed=1" title="键鼠搭子互动体验" width="100%" height="560" style="border:0" loading="lazy" allowfullscreen></iframe>
```

## 从源码构建

在 64 位 Windows 上启用 .NET Framework 4.8，打开 Windows PowerShell 并进入仓库根目录，运行 `.\build.ps1`。编译完成后，可直接打开 `发布\键鼠搭子.exe`。构建使用系统的 C# 编译器，键盘模板和形象资源已包含在源码中。

要运行桌宠自检，在同一个 PowerShell 窗口执行以下命令。自检会绘制桌宠形象，检查实体按键映射、触键动画、鼠标反馈和设置，并在临时目录写入测试结果。

```powershell
$checkDir = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("键鼠搭子自检-" + [guid]::NewGuid().ToString("N")))
$frame = Join-Path $checkDir.FullName 'frame.png'
$run = Start-Process -FilePath '.\发布\键鼠搭子.exe' -ArgumentList @('--check', ('"' + $frame + '"')) -Wait -PassThru
if ($run.ExitCode -ne 0) { throw "自检失败，退出码 $($run.ExitCode)" }
```

桌宠代码在 [src](src)，互动网站在 [docs](docs)。[键盘模板来源](src/布局来源.md)和[自定义模板示例](src/自定义键盘示例.xml)随源码提供。
在 Windows PowerShell 中运行 `.\tests\update.test.ps1` 可验证自动更新与失败恢复。在仓库根目录运行 `node --test tests/*.test.mjs` 可验证网页触键、动作和下载计数。

## 使用说明

键鼠搭子由 Gerson369 个人开发，免费使用。请勿收费转卖，也不得将修改后的版本对外发布。
