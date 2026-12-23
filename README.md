# KeyboardCleaner · 键盘清洁助手

简体中文 · [English](README.en.md)

[![Windows 构建与测试](https://github.com/hehaowen-Geek/KeyboardCleaner/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/hehaowen-Geek/KeyboardCleaner/actions/workflows/windows.yml)
[![最新版本](https://img.shields.io/github/v/release/hehaowen-Geek/KeyboardCleaner)](https://github.com/hehaowen-Geek/KeyboardCleaner/releases/latest)
[![发布附件下载量](https://img.shields.io/github/downloads/hehaowen-Geek/KeyboardCleaner/total)](https://github.com/hehaowen-Geek/KeyboardCleaner/releases)
[![许可证](https://img.shields.io/github/license/hehaowen-Geek/KeyboardCleaner)](LICENSE)

擦拭笔记本键盘时，临时屏蔽普通按键。鼠标和触控板仍可用。可自定义 5–300 秒倒计时，随时点击临时解锁，或按 **Ctrl + Alt + Esc** 结束清洁。

**[下载 KeyboardCleaner.exe](https://github.com/hehaowen-Geek/KeyboardCleaner/releases/latest/download/KeyboardCleaner.exe)**　·　[版本说明与 SHA-256 校验值](https://github.com/hehaowen-Geek/KeyboardCleaner/releases/latest)　·　[反馈问题](https://github.com/hehaowen-Geek/KeyboardCleaner/issues/new/choose)

<p align="center">
  <img src="docs/ready.png" alt="键盘可用，可选择 30 秒、1 分钟或 2 分钟" width="48%">
  <img src="docs/cleaning.png" alt="清洁模式倒计时与鼠标退出按钮" width="48%">
</p>

## 快速开始

从 [v1.1.0](https://github.com/hehaowen-Geek/KeyboardCleaner/releases/tag/v1.1.0) 起，支持自定义时长、临时解锁和组合键退出。

适用于装有 .NET Framework 4.8 或更高版本的 Windows 10 / 11。下载 `KeyboardCleaner.exe` 后双击即可运行，无需安装或管理员权限。发布的 EXE 未做代码签名。可以用 PowerShell 运行 `Get-FileHash .\KeyboardCleaner.exe -Algorithm SHA256`，将结果与对应版本发布页上的校验值进行比对。

如果拿到的是源码，解压后在包含 `build.ps1` 的目录打开 PowerShell，依次执行以下命令。程序打开后仍可正常打字。

```powershell
powershell.exe -NoProfile -File .\build.ps1
.\bin\KeyboardCleaner.exe
```

## 使用方法

1. 先保存重要内容，确认鼠标可用。启动时显示“键盘可用”，此时仍能正常打字。
2. 选择 **30 秒、1 分钟（默认）或 2 分钟**，也可以点击 **自定义** 输入 5–300 之间的整数秒数，例如 75 秒。空值、小数和越界值会禁用开始按钮，可直接点预设恢复。松开所有按键，用鼠标左键点击 **开始清洁**。回车和空格不会启动清洁。
3. 等到窗口显示 **清洁模式已开启** 和倒计时再擦拭。窗口会临时置顶，鼠标、滚轮和触控板指针仍可操作。注意避开触控板，以免误点。
4. 需要临时打字时，先停止擦拭，用鼠标或触控板点击 **临时解锁**。键盘立即可用，原倒计时继续。只有点击 **继续清洁** 且松开所有按键后才会重新屏蔽。时间用完后本轮结束，程序不会自动重新屏蔽。
5. 倒计时变橙时请停止擦拭并松开所有按键。点击 **结束清洁，恢复键盘**，或先按住 **Ctrl 和 Alt**，再按一下 **Esc** 并松开。也可以关闭或最小化窗口，或等待倒计时结束。组合键只在实际屏蔽期间生效，退出后程序窗口保留。

### 如何强制退出

**如果窗口消失、倒计时卡住、屏幕切换或按键仍触发功能，请立即停止擦拭。** 先尝试点结束按钮或关闭窗口。必要时用鼠标右键点击任务栏，打开任务管理器，在“详细信息”中结束 `KeyboardCleaner.exe`。重新打开程序时，键盘仍处于可用状态。

## 屏蔽范围和例外

- 程序只在清洁期间使用 [Windows 低级键盘钩子](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc)，处理当前交互桌面的普通按键、系统按键及其抬起消息。笔记本内置键盘和外接键盘都会受影响，部分模拟键盘输入也可能被拦截。程序不安装鼠标钩子，不使用 `BlockInput`。
- **请避开 Ctrl + Alt + Del**。这是由 [Winlogon 注册的安全注意序列](https://learn.microsoft.com/en-us/windows/win32/secauthn/initializing-winlogon)，普通程序无法拦截。登录、锁屏和 UAC 安全桌面不在当前桌面钩子的覆盖范围内。也不要依赖它拦截高权限窗口、远程会话或其他输入通道。
- **请避开电源键、睡眠键和 Fn 组合键**。视机型而定，亮度、音量、飞行模式、键盘背光、性能模式等可能由固件、控制器或厂商驱动直接处理，未必产生可拦截的键盘消息。参见微软的 [ACPI 设备说明](https://learn.microsoft.com/en-us/windows-hardware/drivers/bringup/acpi-defined-devices)和[显示热键事件说明](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/supporting-display-output)。
- Windows 可能在钩子响应过慢时静默移除它，应用无法可靠检测每一次移除。不要把清洁模式当成安全锁。倒计时结束或提前退出时，仍被按住的键可能继续产生输入。

## 恢复机制

- 每次开始清洁都按 [GetTickCount64](https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/nf-sysinfoapi-gettickcount64) 设定固定截止时刻，最长 300 秒。临时解锁会结束本轮钩子。继续时会重新检查按键和桌面，并沿用原截止时刻。界面、独立的键盘消息线程和按键回调都会检查截止时间。调整系统日期或时间不会延长本轮清洁。
- 后台线程按最长 50 毫秒的等待间隔处理消息。界面超过 3 秒未更新，或清洁中的消息线程停顿达到 750 毫秒，下一次检查会结束本轮。检测到输入桌面切换、系统挂起或恢复、窗口隐藏、最小化或系统结束会话也会取消。恢复响应后不会自行重启。
- 结束时先切换为放行，再在工作线程清理钩子。安装失败、线程异常和窗口退出都有清理路径。即使进程被强制结束，钩子也不能在该进程外继续工作。程序不禁用设备、不写注册表、不增加服务、计划任务或开机启动项。不会保存或上传按键内容。

## 离线构建和安全测试

构建脚本只使用 Windows 自带的 .NET Framework C# 编译器和本机程序集，不需要 .NET SDK、NuGet 或网络连接。在项目根目录执行以下命令可同时构建应用并运行测试。

```powershell
powershell.exe -NoProfile -File .\build.ps1 -Test
```

正常使用只需要 `bin\KeyboardCleaner.exe`。测试程序 `bin\KeyboardCleaner.Tests.exe` 以 `SAFE_TESTS` 编译，编译时排除了安装键盘钩子的原生入口。测试不启动正式应用、不向系统注入输入。它使用模拟键盘和可控时钟验证消息过滤、超时边界、异常退出和会话隔离，另用系统时钟验证界面无响应的超时恢复，并检查原生消息等待和桌面查询。隐藏窗口测试将模拟状态预览保存在 `bin` 目录。

自动测试不验证真实按键是否被 Windows 拦截。如需现场验证，请本人在场，先保存工作，打开空白记事本，再到清洁助手里选择 30 秒档。确认清洁模式已开启后，用鼠标点入空白文档，轻按一个普通字母并松开，观察是否出现字符。用鼠标结束清洁后再试一次，检查输入是否恢复。不要用电源键或系统快捷键做测试。

## 源码导览

| 文件 | 内容 |
| --- | --- |
| [CleaningSession.cs](src/CleaningSession.cs) | 清洁状态、固定截止时间、无响应检测及异常清理 |
| [WindowsKeyboard.cs](src/WindowsKeyboard.cs) | 键盘钩子、消息循环及输入桌面检查 |
| [ExitShortcut.cs](src/ExitShortcut.cs) | 仅跟踪 Ctrl、Alt 和 Esc 的按下状态，防止 Esc 自动重复触发退出 |
| [MainForm.cs](src/MainForm.cs) 和 [Artwork.cs](src/Artwork.cs) | 鼠标操作、状态提示和倒计时 |
| [tests](tests) | 模拟键盘、计时和隐藏窗口测试 |

## 反馈与贡献

可以[报告问题](https://github.com/hehaowen-Geek/KeyboardCleaner/issues/new?template=bug_report.yml)或[提出功能建议](https://github.com/hehaowen-Geek/KeyboardCleaner/issues/new?template=feature_request.yml)。请勿附带真实输入内容或包含个人信息的截图。

每次推送分支或提交拉取请求后，[GitHub Actions](https://github.com/hehaowen-Geek/KeyboardCleaner/actions/workflows/windows.yml) 会在 Windows 上构建和测试，再核对下载包中的文件及 SHA-256。新建正式版本标签时会自动发布 EXE 和校验文件。详见[维护与发布说明](docs/RELEASING.md)。

项目采用 [MIT 许可证](LICENSE)。
