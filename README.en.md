# KeyboardCleaner

[简体中文](README.md) · English

[![Windows build and tests](https://github.com/hehaowen-Geek/KeyboardCleaner/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/hehaowen-Geek/KeyboardCleaner/actions/workflows/windows.yml)
[![Latest release](https://img.shields.io/github/v/release/hehaowen-Geek/KeyboardCleaner)](https://github.com/hehaowen-Geek/KeyboardCleaner/releases/latest)
[![Release asset downloads](https://img.shields.io/github/downloads/hehaowen-Geek/KeyboardCleaner/total)](https://github.com/hehaowen-Geek/KeyboardCleaner/releases)
[![License](https://img.shields.io/github/license/hehaowen-Geek/KeyboardCleaner)](LICENSE)

Temporarily block ordinary keystrokes while you wipe your laptop keyboard. Your mouse and touchpad stay active. Set a timer for 5–300 seconds, click to type temporarily, or press **Ctrl + Alt + Esc** to end cleaning.

**[Download KeyboardCleaner.exe](https://github.com/hehaowen-Geek/KeyboardCleaner/releases/latest/download/KeyboardCleaner.exe)** · [Release notes and SHA-256 checksum](https://github.com/hehaowen-Geek/KeyboardCleaner/releases/latest) · [MIT license](LICENSE)

<p align="center">
  <img src="docs/ready.png" alt="Keyboard enabled, with one minute selected" width="48%">
  <img src="docs/cleaning.png" alt="Cleaning mode with a countdown and a button to restore typing" width="48%">
</p>

## Getting started

Custom timers, temporary unlock and the exit shortcut are available from [v1.1.0](https://github.com/hehaowen-Geek/KeyboardCleaner/releases/tag/v1.1.0).

Requires Windows 10 or 11 with .NET Framework 4.8 or later. The portable EXE runs without installation or administrator privileges. It is unsigned. To check the download, run the following command in PowerShell and compare the result with the checksum for your release.

```powershell
Get-FileHash .\KeyboardCleaner.exe -Algorithm SHA256
```

The app's interface is in Simplified Chinese.

1. Save your work, check that your mouse works, and open `KeyboardCleaner.exe`. **键盘可用** means you can still type.
2. Choose **30 秒** (30 seconds), **1 分钟** (1 minute, the default), or **2 分钟** (2 minutes). You can also select **自定义** and enter a whole number of seconds from 5 to 300. Invalid values disable the start button. Release all keys and left-click **开始清洁** (Start cleaning). Enter and Space cannot start a session.
3. Wait for **清洁模式已开启** (Cleaning mode active) and the countdown before wiping. Avoid touching the touchpad accidentally.
4. To type temporarily, stop wiping and click **临时解锁** (Unlock temporarily). The original timer keeps running. Release all keys and click **继续清洁** (Resume cleaning) to block input again. The keyboard stays available if the timer runs out.
5. Stop wiping and release all keys when the timer turns orange. To finish early, click **结束清洁，恢复键盘**, minimize the window, or close it. While blocking is active, you can also hold **Ctrl and Alt**, tap **Esc**, and release the keys. This ends cleaning and leaves the app open.

## If something goes wrong

**Stop wiping immediately** if the countdown freezes, the window disappears, the desktop changes, or keys still trigger actions. Click the stop button or close the window. If necessary, right-click the Windows taskbar, open **Task Manager**, find `KeyboardCleaner.exe` under **Details**, and select **End task**.

The [session controller](src/CleaningSession.cs) uses a fixed deadline that key presses and system clock changes cannot extend. It ends the session on the next check if the interface stalls for 3 seconds or the keyboard message loop stalls for 750 milliseconds. A desktop switch, suspend, or resume also cancels the session when detected. Restarting the app always leaves typing enabled.

## Which keys can still work?

The [Windows keyboard hook](src/WindowsKeyboard.cs) covers built-in and external keyboards on the current desktop. It can also affect simulated keystrokes. The app never records typed text, disables devices, changes system settings, or adds itself to startup.

- Avoid **Ctrl + Alt + Delete**. [Windows reserves this sequence](https://learn.microsoft.com/en-us/windows/win32/secauthn/initializing-winlogon). The hook cannot cover the sign-in screen, lock screen, or secure UAC desktop.
- Avoid **Power**, **Sleep**, and **Fn shortcuts**. Firmware or vendor drivers may handle brightness, volume, backlighting, and similar controls directly.
- Do not rely on cleaning mode in elevated windows or remote sessions. [Windows may silently remove a slow hook](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc), even while the countdown is visible.

## Build and test offline

From the project root, run the following in PowerShell. The script uses the .NET Framework C# compiler included with Windows. It needs no package downloads.

```powershell
powershell.exe -NoProfile -File .\build.ps1 -Test
```

Omit `-Test` to build only the app. The standalone executable is `bin\KeyboardCleaner.exe`.

The [tests](tests) simulate keyboard events, exercise timeout and recovery paths, and render a hidden window. The test build excludes the native hook installer. These tests cannot confirm that physical keystrokes are blocked on your laptop.

[Report a bug or suggest a feature](https://github.com/hehaowen-Geek/KeyboardCleaner/issues/new/choose). For bugs, include your Windows version, the selected duration, and whether you could exit with the mouse. Keep private information out of screenshots.
