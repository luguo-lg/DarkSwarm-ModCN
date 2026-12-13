# DarkSwarm 改装汉化

为《黑暗虫群》Alpha 5 的改装菜单补上 **33 个中文名称和效果说明**，支持四排改装和单排近战。非官方 Windows 桌面工具。

游戏在前台时，工具只在本机识别右下角的文字，叠加显示中文。不改游戏文件，不读取游戏内存，不注入进程，不模拟按键，不保存或上传画面。

## 下载与使用

1. 打开 [最新版下载页](https://github.com/luguo-lg/DarkSwarm-ModCN/releases/latest)，在 **Assets** 下下载 `DarkSwarm改装汉化-1.3.2-27320687.zip`，完整解压。
2. 双击 `DarkSwarm改装汉化.exe`。任务栏右下角出现 **译**，就表示工具已启动。若已开着旧版，请先右键旧图标退出。
3. 回到游戏，打开改装页，稍等片刻即可看到中文标题。把鼠标停在格子上，底部会显示对应说明。

双击 **译** 可暂停或恢复。右键可切换为左侧中英对照，或退出工具。[查看详细使用说明](./DarkSwarm改装汉化-1.3.2/先看这里.txt)

**只想查词？** 下载 [改装中文速查.html](https://raw.githubusercontent.com/luguo-lg/DarkSwarm-ModCN/main/DarkSwarm改装汉化-1.3.2/改装中文速查.html) 并保存到本地，或打开压缩包内的同名文件。双击后按 `Ctrl + F` 搜索英文，无需运行程序。

## 适用范围

- 仅适配 **DarkSwarm Closed Alpha 5 · 构建 27320687**。游戏选简体中文、16:9 无边框窗口，推荐 2560 × 1440 和默认界面缩放。
- 需要 Windows 10/11 64 位及 Windows 英语光学字符识别（OCR）组件。缺少组件时可直接使用离线速查表。
- 快速移动时可能短暂显示英文，停稳后工具会重试。无法确认的内容保留原文。4K 仅完成离线模拟，尚待原生 4K 实测。截图或录屏可能只显示原文。
- EXE 未签名，Windows SmartScreen 可能提示或拦截。可自行编译或使用离线速查表。

## 从源码编译

在仓库根目录打开 Windows PowerShell 5.1 或 PowerShell 7，运行以下命令。脚本调用系统自带的 .NET Framework 编译器，并将 [词库](./源码/词库.tsv) 嵌入程序。

```powershell
.\源码\编译.ps1
```

输出文件为 `DarkSwarm改装汉化-1.3.2\DarkSwarm改装汉化.exe`。

## 制作与许可

代码与词库由 Codex 辅助编写，社区文案、配图和复核由 Antigravity（Gemini）协助，实机测试与核对由玩家完成。

本项目原创代码与文档采用 [MIT 许可](./LICENSE)。游戏名称及原文归各自权利人所有。
