# DockSprig（.NET Framework 4.8 版）

这是 DockSprig 的 **net48 分支**：基于 .NET 8 源码改到 .NET Framework 4.8（运行时由系统提供、进程间共享，内存与磁盘占用更低）。

![Branch](https://img.shields.io/badge/branch-net48-orange)
![Version](https://img.shields.io/badge/source-v1.1.0--net48-blue)
![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6)
![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4)
![Size](https://img.shields.io/badge/zip-~0.7%20MB-informational)

## 效果图

在相同主题和演示数据下，`net48` 的 Dock、时间胶囊、状态胶囊与启动台画面和 `main` 一致。查看 [主分支效果图](https://github.com/ShiraiYuzen/DockSprig/blob/main/README.md#效果图)。

## 1.1.0 · 青绿玻璃统一界面与效率增强

- 全应用统一 DockSprig 青绿玻璃设计语言（顶部灵动岛、电源菜单、状态面板、启动台、设置页、更新/输入弹窗与安装器），补齐 Win11 标题栏染色、玻璃胶囊 Tooltip 与细滚动条。
- 启动台与 Dock 文件夹图标统一圆角磁贴化，Dock 文件夹升级为紧贴图标弹出的紧凑玻璃卡片。
- 新增 Dock 与状态胶囊边缘自动隐藏（关闭 / 智能遮挡隐藏 / 始终自动隐藏）。
- 顶部灵动岛新增日期星期显示、单击迷你月历、点击穿透开关、SMTC 专辑封面与点击切回播放器。
- 启动台新增全局快捷键（默认 `Alt+Space`，支持设置页录制自定义）与方向键选中、回车直启。
- 状态胶囊新增独立屏幕亮度调节（WMI 内置屏 / DDC-CI 外接屏）与电池详情面板。

## 1.0.0 · 透明玻璃界面

- Dock 和状态胶囊采用可调透明度的玻璃底板和双层细亮边，前台应用以水蓝短线标记。
- 状态胶囊按可见图标自适应分成两排，启动台每页固定为 7 列 × 4 行。
- 设置页使用浅色配色，「外观」可即时预览玻璃透明度和圆角。

## net48 版下载入口

下载前可查看 [Code signing policy](https://github.com/ShiraiYuzen/DockSprig#code-signing-policy) 和 [Privacy policy](https://github.com/ShiraiYuzen/DockSprig#privacy-policy)。

- 发布列表：`https://github.com/ShiraiYuzen/DockSprig/releases`（找 tag 以 `-net48` 结尾的发布，如 `v1.1.0-net48`）
- 解压 `DockSprig-net48-<版本>.zip` 后双击 `DockSprig.exe` 即可运行；目标机需已安装 **.NET Framework 4.8**。
- 应用内「检查更新」会查找标签以 `-net48` 结尾的版本。发现新版本后，点击「打开发布页下载」获取 ZIP。

## 与 main 分支的区别

| | net48 分支（本分支） | main 分支（.NET 8） |
| --- | --- | --- |
| 运行时 | .NET Framework 4.8（系统自带、进程间共享） | .NET 8 自包含单文件（打包运行时） |
| 内存占用 | 稳定约 212 MB | ~300+ MB |
| 安装包 | ~0.7 MB 的 zip（目标机需装 .NET 4.8） | ~70 MB 单文件 exe（无需预装运行时） |
| 更新方式 | 应用内检查更新，打开对应的 Release 页面手动下载 ZIP | Velopack 安装版 + 应用内自动更新 |
| 适合场景 | 想显著降低内存 / 磁盘占用的机器 | 追求开箱即用、自动更新、免装运行时 |
| 状态 | 实验分支，同步共用外观与布局改动 | 正式主线 |

## 许可证

[MIT License](LICENSE)

Copyright © 2026 ShiraiYuzen。此许可涵盖由 ShiraiYuzen 拥有版权的项目源码。第三方材料适用各自的许可。

## 致谢

- 感谢 .NET / WPF 社区的各项开源资料与示例。

> ⚠️ 这是 **net48 实验分支**。稳定的正式版（.NET 8 自包含）请去仓库 `main` 分支 / 正式 Release。
> 两个分支同步外观与布局改动，分别维护各自的运行时与更新方式。
