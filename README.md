# 透明弹幕姬

一个轻量的 Windows 桌面弹幕悬浮器。输入自己的弹幕姬网址，即可把网页弹幕以**逐像素透明、无边框、置顶、鼠标穿透**的形式显示在桌面上。

基于 C#、WPF 和 Microsoft Edge WebView2，不需要 AutoHotkey，也不需要修改弹幕姬服务。

## 功能

- 首次启动输入网址，之后自动记住。
- WebView2 逐像素透明，不依赖黑白抠色。
- 窗口无边框、置顶，透明区域可鼠标穿透。
- 独立调整窗口位置、尺寸和网页内容缩放。
- 记住窗口位置、尺寸和缩放比例。
- 阻止贴边拖动意外最大化。
- 单实例运行，避免重复窗口和快捷键冲突。
- 便携发布包，无需安装项目本身。

## 普通用户使用

1. 在仓库的 **Releases** 页面下载最新的 `TransparentDanmakuOverlay-win-x64.zip`。
2. 完整解压，不要直接在压缩包里运行。
3. 双击 `启动弹幕姬.cmd` 或 `DanmakuOverlay.exe`。
4. 首次启动时粘贴自己的完整弹幕姬网址，然后点击“启动透明弹幕姬”。

网址仅保存在本机程序目录的 `danmaku-url.txt` 中。下次启动会自动加载。

> 弹幕网页本身需要支持透明背景。如果网页规定了不透明底色，容器会尊重并显示该网页底色。

## 快捷键

| 快捷键 | 功能 |
| --- | --- |
| `Ctrl + Alt + D` | 在透明悬浮与窗口调整模式之间切换 |
| `Ctrl + Alt + ↑` | 放大弹幕内容，每次 10% |
| `Ctrl + Alt + ↓` | 缩小弹幕内容，每次 10% |
| `Ctrl + Shift + R` | 强制恢复为右侧可调整的浮动窗口 |
| `Ctrl + Alt + Q` | 关闭弹幕姬 |

调整模式下，拖动顶部栏移动窗口，拖动底部栏调整窗口尺寸。完成后按 `Ctrl + Alt + D` 返回透明悬浮。

内容缩放范围为 50%–250%。

## 更换弹幕姬网址

1. 按 `Ctrl + Alt + Q` 关闭程序。
2. 删除程序目录中的 `danmaku-url.txt`。
3. 重新启动并输入新网址。

## 运行环境

- Windows 10 / 11，64 位。
- Microsoft Edge WebView2 Runtime。多数 Windows 11 系统已预装。
- 若提示 WebView2 初始化失败，请从[微软官方页面](https://developer.microsoft.com/zh-cn/microsoft-edge/webview2/)安装运行时。

## 从源码构建

无需安装 Visual Studio。项目使用 Windows 自带的 .NET Framework C# 编译能力，并通过 PowerShell 构建。

在仓库根目录运行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

构建脚本会从 NuGet 官方源下载固定版本的 WebView2 SDK，输出到：

```text
artifacts/DanmakuOverlay/          可直接运行的便携目录
release/                           可分发的 ZIP 成品包
```

也可以指定版本号：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Version 1.0.1
```

## 项目结构

```text
src/DanmakuOverlay.cs       主程序、首次设置窗口及悬浮窗口
src/启动弹幕姬.cmd           便携版启动器
src/使用说明.txt             随成品包附带的中文说明
build.ps1                   一键下载依赖、编译并打包
LICENSE                     本项目 MIT 许可证
THIRD_PARTY_NOTICES.md      第三方组件说明
licenses/                   第三方许可证原文
```

## 隐私

- 不包含任何预设房间地址或私人弹幕姬密钥。
- 不上传网址、配置或窗口状态。
- 不把浏览数据同步给项目作者。
- `danmaku-url.txt`、`overlay-status.json`、`webview2-profile/` 和日志均已加入 `.gitignore`。

弹幕姬网址可能包含房间密钥。使用者不应分享自己运行后生成的 `danmaku-url.txt` 或 WebView2 配置目录。

## 已知限制

- 仅支持 64 位 Windows。
- 独占全屏游戏可能绕过桌面合成；建议使用游戏的“无边框窗口”或“窗口化全屏”模式。
- 未进行商业代码签名，Windows SmartScreen 可能提示未知发布者。
- 网页兼容性取决于对应弹幕姬服务及其页面实现。

## 许可证

本项目以 [MIT License](LICENSE) 发布。

Microsoft Edge WebView2 及其运行库属于第三方组件，适用其各自的许可条款。详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
