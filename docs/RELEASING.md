# 维护与发布

## 检查改动

在项目根目录运行 `powershell.exe -NoProfile -File .\build.ps1 -Test`。确认安全测试通过。自动化只运行编译时移除了原生键盘钩子安装入口的测试程序。请勿在无人操作时启动真实清洁模式。

推送分支、提交拉取请求或在 [Actions](https://github.com/hehaowen-Geek/KeyboardCleaner/actions/workflows/windows.yml) 中手动运行工作流，都会构建并测试程序。构建结果 `KeyboardCleaner-windows` 保留 7 天，包含 `KeyboardCleaner.exe` 和 `SHA256SUMS.txt`。独立的检查步骤会重新计算 SHA-256，并核对文件清单。

## 预演版本号

以下命令只在本地生成示例版本，不创建 Git 标签或 GitHub Release。

```powershell
powershell.exe -NoProfile -File .\build.ps1 -Test -ReleaseTag v1.2.3
(Get-Item .\bin\KeyboardCleaner.exe).VersionInfo.FileVersion
Get-Content .\bin\SHA256SUMS.txt
```

正式标签采用 `v主版本.次版本.修订号`。各段为 0 到 65534 的十进制整数，不能有多余前导零。标签 `v1.2.3` 对应 Windows 文件、程序集和应用清单版本 `1.2.3.0`。未传入标签时使用 [src/app.manifest](../src/app.manifest) 中的默认版本。

## 发布新版本

确认目标提交已经合入 `main`，并且 [Windows 工作流](../.github/workflows/windows.yml) 已通过。将下面的示例版本号替换为未使用的新版本号。最后一条命令会触发公开发布。

```powershell
git switch main
git pull --ff-only
git status --short --branch
git log -1 --oneline
git tag v1.2.3
git push origin refs/tags/v1.2.3
```

只有推送新建的正式版本标签才会触发发布。构建和文件校验通过后，发布任务会核对标签指向，使用本次测试过的 EXE，上传校验文件并生成版本说明。只有该任务获得仓库内容写权限，无需配置个人令牌。

发布后，检查 [Releases](https://github.com/hehaowen-Geek/KeyboardCleaner/releases) 中的版本号、下载链接及校验值。如发布中途失败，先检查运行日志及是否有未发布的草稿。已公开的版本需要修复时，请使用新的版本号。
