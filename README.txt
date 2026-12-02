AutoImeSwitcher v1.1 — Subtitle Edit 4.x 原生中英文输入法自动切换插件
========================================================================

一、插件简介
------------
在 Subtitle Edit 4.x 进程内监听主字幕编辑框 / 双语原文编辑框的光标移动，
读取光标右侧第一个字符，判断为中文汉字或英文字母后，直接通过 Windows
IMM32 API 切换输入法中英文状态。

特点：
1. 零模拟按键、零剪贴板触碰（不依赖 AutoHotkey / Ctrl+C / Shift）。
2. 不产生状态切反：直接读取并校验当前输入法开关与转换模式，幂等切换。
3. 不破坏选区：鼠标拖动框选、双击选词、Shift+方向键选区以及拼音正在
   组词（候选框激活）时完全不介入。

二、安装方法
------------
1. 如发现文件被 Windows 拦截，请先右键 AutoImeSwitcher.dll →「属性」，
   勾选底部的「解除锁定 (Unblock)」→「确定」。
2. 将 AutoImeSwitcher.dll 复制到 Subtitle Edit 的 Plugins 目录：
   - 安装版（默认）：%APPDATA%\Subtitle Edit\Plugins\
   - 绿色便携版：SubtitleEdit.exe 同级目录下的 Plugins\ 文件夹
3. 重启 Subtitle Edit 即可自动在后台生效。

三、使用与暂停
--------------
- 在 Subtitle Edit 菜单栏「工具 (Tools)」→「根据光标处字符自动切换中英文
  （仅光标移动时）」中，可查看运行状态、日志路径，或临时暂停/恢复插件。
- 默认日志路径：%APPDATA%\Subtitle Edit\AutoImeSwitcher.log

四、开源源码与反馈
------------------
- GitHub 仓库：https://github.com/ohlbo/AutoImeSwitcher
- 开源协议：MIT License
