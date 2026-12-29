<p align="center"><img src="docs/Meowse.png" alt="喵标小猫追着橘色光标" width="108"></p>
<h1 align="center">喵标 Meowse</h1>
<p align="center">你的鼠标，猫的工位。</p>

<h3 align="center"><a href="https://github.com/SaturnAurum/Meowse/releases/latest/download/Meowse-win-x64.zip">⬇ 一键下载 Windows 便携版</a></h3>
<p align="center">Windows 10 / 11 x64 · 解压即用 · <a href="https://github.com/SaturnAurum/Meowse/releases/latest">版本说明与校验值</a> · <a href="玩法指南.md">完整玩法指南</a></p>

喵标会跟着光标跑，趴下来等你摸下巴，还能帮你盯进度。给它定好提醒，等上五分钟还没理它，屏幕上就会多出三道爪印。放心，爪印会消失，任务还在。

原始创意来自 Bitan Paul 的 [CatCursor](https://catcursor.space)，基于 miniongk 的开源项目 [PawCursor](https://github.com/miniongk/PawCursor) 二次开发。感谢两位作者和社区贡献者。

## 先玩起来

1. [下载 Meowse-win-x64.zip](https://github.com/SaturnAurum/Meowse/releases/latest/download/Meowse-win-x64.zip)，把整个压缩包解压到一个文件夹。如果旧版正在运行，请先从托盘退出。
2. 打开文件夹，双击 **Meowse.exe**。请保留同目录的 DLL 文件。首次使用会见到一只小黑猫。
3. 想换成暹罗猫，右击任务栏右下角的喵标图标，选择 **切换花色 → 暹罗猫 · 海豹重点色**。图标可能藏在向上的小箭头里。

程序需要 .NET Framework 4.8 和 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。当前版本未做数字签名，文件校验值见[发布页](https://github.com/SaturnAurum/Meowse/releases/latest)。

| 玩法 | 操作 |
| --- | --- |
| 拍激光点 | 在「光标玩具」里选「激光红点 · 拍爪」，单击拍打，停住看它伏低再扑 |
| 摸摸猫 | 按 Ctrl + Alt + 空格，滚轮转身，双击翻肚。鼠标暂时由猫咪接管，按 Esc 或右键退出 |
| 今日计划 | 按 Ctrl + Alt + T，切到「今日计划」输入「10分钟后提醒我喝水」 |
| 抓屏 | 右击托盘里的喵标图标，打开「猫咪监工 → 现在挠一下」 |
| 其他伙伴 | 托盘里可以切换七种猫咪花色和两款哈士奇造型 |

[玩法指南](玩法指南.md) 含快捷键冲突、催办、退出和更换光标等完整操作。

## 数据与账号

- 动画、触摸、预设吐槽和任务管理在本机运行。计划仅管理当天。为保留已有配置和清单，喵标沿用旧版的设置目录 `%LOCALAPPDATA%\PawCursor`。程序需在猫咪跟随模式下运行才能显示提醒。
- 默认根据前台应用类别、鼠标动作和距上一次输入的时间选择台词。可在「猫咪吐槽」中关闭应用识别。浏览器标题分类需要另行开启。它不会截屏或记录输入内容，活动信息不会传给聊天模型。
- 普通 AI 聊天需另装兼容的官方 Windows Codex 应用并登录自己的账号。程序会把本次普通聊天、最近最多五轮普通问答和角色设定交给 Codex，使用该账号的额度。希望事项只在本机处理时，请使用「今日计划」页面。本项目不含账号、密钥和个人设置。

## 源码构建

需要 64 位 Windows PowerShell 或 PowerShell 7、.NET Framework 4.8，以及 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。以下命令在项目根目录运行。首次构建会把手动下载的 SDK 包缓存到 `obj`，构建脚本会校验 SHA-256。包来源见 [NuGet](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50)。

```powershell
$pkg = 'microsoft.web.webview2.1.0.4402.50.nupkg'
Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4402.50/$pkg" -OutFile "../$pkg"
.\build.ps1 -SdkPackage "../$pkg" -Test
.\bin\Meowse.exe
```

`-Test` 使用模拟输入和离线 WebView2 验证桌面动作、抚摸、计划、抓屏与声音触发。构建输出在 `bin`。src/Meowse.ico 是喵标图标，src/cat.ico 为上游原图标。旧版 `-Independent` 只构建纯 C# 基础角色，不含本分支的互动功能。

若准备发布便携版，保留生成的两个 DLL、完整 Microsoft 声明、[LICENSE](LICENSE)、[CREDITS.txt](CREDITS.txt)、[玩法指南](玩法指南.md)和[快速上手](先读我.txt)，与 EXE 一起压缩。不要把本机设置或登录状态加入发布包。

## 来源和许可

喵标由社区独立维护，使用 [PawCursor 历史版本 5c14d85](https://github.com/miniongk/PawCursor/tree/5c14d85cc7d69bc18fe29f85533e215babea34f1)。Cat Cursor 动画由 [Bitan Paul](https://www.catcursor.space/) 创作，Windows 移植由 [miniongk](https://github.com/miniongk/PawCursor) 完成。保留该提交随附的 [MIT 许可](LICENSE)，完整出处和 WebView2 说明见 [CREDITS.txt](CREDITS.txt)。
