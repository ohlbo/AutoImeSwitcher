# AutoImeSwitcher

专为 **Subtitle Edit 4.x** 设计的原生 C# 输入法自动切换插件，用于精修双语字幕时彻底解决手动频繁切换中英文输入法的痛点。

在 Subtitle Edit 同进程内监听字幕编辑框的光标移动，直接读取**光标右侧第一个字符**判断语种，并通过 Windows `IMM32` API 自动同步输入法中英文状态。

## 核心特性

- **同进程直读光标字符**：支持 Subtitle Edit 主字幕编辑框（`textBoxListViewText`）与翻译/双语原文编辑框（`textBoxListViewTextOriginal`），兼容 `SimpleTextBox` 与开启语法着色/拼写检查后的 `AdvancedTextBox`。
- **零剪贴板污染**：直接读取 WinForms 控件文本与 `SelectionStart`，绝不使用 `Ctrl+C` 等方式探测字符。
- **零状态切反**：通过 `ImmIsIME`、`ImmGetOpenStatus` 与 `IME_CMODE_NATIVE` 精确读取并幂等设置目标状态，彻底告别外部脚本盲发 `Shift` 导致的中英反转；若当前处于 `en-US` 美式键盘且目标为中文，会自动切到已安装的 `zh-*` 中文输入法。
- **零选区/组词破坏**：仅在鼠标左键点击抬起（无拖拽）及方向键/`Home`/`End`/`PageUp`/`PageDown` 抬起时触发；存在文本选区（`SelectionLength > 0`）或拼音正在组词（`GCS_COMPSTR > 0`）时完全不干预。
- **支持手动临时覆盖**：打字过程中不会强行纠正；如需临时在汉字前输入英文，按一次 `Shift` 即可正常输入，直到下次移动光标才会重新判定。

## 安装与使用（普通用户）

1. 前往 [Releases](https://github.com/ohlbo/AutoImeSwitcher/releases) 下载 `AutoImeSwitcher-v1.1.zip` 并解压。
2. 若被 Windows 拦截，右键 `AutoImeSwitcher.dll` → **属性** → 勾选底部的 **解除锁定 (Unblock)** → **确定**。
3. 将 `AutoImeSwitcher.dll` 放入 Subtitle Edit 的 `Plugins` 目录：
   - **安装版**：`%APPDATA%\Subtitle Edit\Plugins\`
   - **便携版**：`SubtitleEdit.exe` 同级目录下的 `Plugins\`
4. 重启 Subtitle Edit 即可自动在后台运行。
5. 如需查看状态或临时暂停/恢复，可在菜单栏 **工具 (Tools)** → **根据光标处字符自动切换中英文（仅光标移动时）** 中操作。

> **兼容性说明**：本插件面向 **Subtitle Edit 4.x**（.NET Framework 4.x / WinForms）。若为跨平台 Avalonia 架构的 Subtitle Edit 5，其插件机制与界面控件已全面重构，本插件不适用。

## 仓库结构

```text
AutoImeSwitcher/
├── src/
│   ├── AssemblyInfo.cs       # 程序集版本与元信息
│   ├── AutoImeSwitcher.cs    # IPlugin 入口、进程级去重、诊断与菜单开关
│   ├── CaretWatcher.cs       # UI 线程消息过滤器与选区/控件作用域守卫
│   ├── ImeController.cs      # IMM32 状态读取/切换与中文键盘布局兜底
│   ├── NativeMethods.cs      # user32.dll / imm32.dll P/Invoke 声明
│   ├── PluginLogger.cs       # 运行日志（%APPDATA%\Subtitle Edit\AutoImeSwitcher.log）
│   └── TextClassifier.cs     # 光标右侧字符语种识别与中性字符回退逻辑
├── tests/
│   └── AutoImeSwitcher.Tests.cs  # 语种识别、选区保护、剪贴板零污染及 IMM32 集成测试
├── scripts/
│   └── build.ps1             # 一键编译、测试、打包与部署脚本
├── LICENSE                   # MIT License
├── README.md                 # 项目说明（中文）
└── README.txt                # 随发行压缩包分发的使用说明
```

## 从源码编译、测试与打包

使用 Windows 自带的 .NET Framework 4.x `csc.exe` 即可零依赖编译：

```powershell
# 仅编译到 dist\AutoImeSwitcher.dll
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1

# 编译并运行自动化测试
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1 -Test

# 编译、测试并生成发行压缩包 dist\AutoImeSwitcher-v1.1.zip
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1 -Test -Package

# 编译、测试并直接部署到本机 Subtitle Edit 插件目录（%APPDATA%\Subtitle Edit\Plugins\）
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1 -Test -Deploy
```

## 开源协议

本项目基于 [MIT License](./LICENSE) 开源。
