# V2rayNFastPicker

V2rayNFastPicker is a tiny bilingual floating helper for v2rayN on Windows.

V2rayNFastPicker 是一个 Windows 上给 v2rayN 使用的小型中英文双语悬浮工具。

## Features / 功能

- Test the current v2rayN group with `Ctrl+R`.
- Show the three fastest nodes.
- Switch to a selected node by clicking the v2rayN row and pressing `Enter`.
- Restore v2rayN from the system tray by launching `v2rayN.exe` from the same folder.
- Compact mac-style floating window.
- Edge docking and auto-hide.
- Bilingual UI: Chinese / English.

## Usage / 使用

1. Put `V2rayNFastPicker.exe` in the same folder as `v2rayN.exe`.
2. Run `V2rayNFastPicker.exe`.
3. Click `测速 / Test`.
4. Pick one of the three fastest nodes.

把 `V2rayNFastPicker.exe` 放到 `v2rayN.exe` 同目录，运行后点击 `测速 / Test`，再从最快三个节点中选择一个即可。

## Build / 构建

This project builds with the Windows built-in .NET Framework C# compiler, no .NET SDK required.

本项目使用 Windows 自带的 .NET Framework C# 编译器构建，不需要安装 .NET SDK。

```powershell
.\build.ps1
```

The output will be written to:

```text
release\V2rayNFastPicker.exe
```

## Files / 文件

- `src/V2rayNFastPicker.cs`: WinForms source code.
- `assets/V2rayNFastPicker.ico`: app icon.
- `assets/V2rayNFastPicker-icon.png`: icon preview.
- `release/V2rayNFastPicker.exe`: prebuilt executable.
- `release/V2rayNFastPicker-Guide.txt`: bilingual guide.

## Notes / 说明

- The tool does not edit v2rayN configuration files.
- The tool only operates on the group currently shown in v2rayN.
- Some Chinese UI keywords from v2rayN, such as `活动`, `总下载`, and `毫秒`, are intentionally kept in the parser.

本工具不会修改 v2rayN 配置文件，只操作 v2rayN 当前显示的分组。源码里保留了一些 v2rayN 表格解析所需的中文关键字，请不要翻译它们。
