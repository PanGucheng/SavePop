# Changelog

All notable changes to **SavePop** are documented in this file.

## [1.4.0] - 2026-12-17
### Added
- **Bilingual UI (简体中文 / English)**：新增中英双语支持，默认跟随 Windows 系统显示语言自动切换，也可在托盘「语言 / Language」菜单中随时手动切换（无需重启）。
- **GitHub Actions CI & Release**：新增自动化编译测试（`ci.yml`）与标签自动公开构建发布（`release.yml`）工作流。
- **Open-Source Community Docs**：新增英文文档 `README_EN.md`、动态操作演示 `assets/demo.gif`、Issue 模板、`CONTRIBUTING.md`、`.gitattributes` 与 `.editorconfig`。

## [1.3.0] - 2026-12-17
### Changed
- **迁移至 `.NET Framework 4.8`（x64）纯单文件**：利用 Windows 10 / 11 系统自带运行时，单文件 `SavePop.exe` 从 `72.01 MB` 缩减至 **`~168 KB`**（缩小 440 倍），零多余 DLL、零 `%TEMP%` 临时解压，空闲工作集降至 **6.4 MB**。
- **纯原生 Win32 托盘实现**：移除 `System.Windows.Forms` 依赖，改用 `Shell_NotifyIconW`（支持资源管理器重启自动恢复）+ `LoadIconWithScaleDown` 高 DPI 加载。
- **高清 9 档全 DPI 图标**：重绘涵盖 `16–256px` 的九档清晰圆角图标，优化内部留白比例。
### Fixed
- 修复现代圆角「关于」窗口中 `DragMove()` 吞掉按钮与超链接点击事件的问题。

## [1.2.0] - 2026-12-17
### Added
- **Microsoft Edge 本地 PDF 适配**：通过 Windows UI Automation 缓存读取 `OmniboxViewViews` 地址栏，支持本地 PDF 原地批注保存后复制（自动忽略网页 URL 与地址栏编辑态）。
- **键盘流 `Ctrl+C` 快捷复制**：浮窗亮起期间支持按 `Ctrl+C` 直接复制文件，提供托盘开关及「有选区时 `Ctrl+C` 也复制文件」选项。
- **点击外部隐藏弹窗**：通过鼠标 Raw Input 支持点击浮窗外任意位置立即淡出隐藏。
- **小图标模式 & 复制反馈动画**：新增 `36 × 36 DIP` 紧凑图标模式，以及「轻环绘勾」/「轻盈浮现」/「关闭」三档反馈动画；浮窗改为瞬时弹出 + `25 ms` 轻淡出。
- **原生 Windows 11 托盘菜单 & 现代圆角关于页**：菜单改用 Win32 `TrackPopupMenuEx`，关于页改用无边框圆角卡片并内嵌开发者头像与可点击 GitHub 链接。

## [1.1.0] - 2026-12-17
### Added
- **WPS Office 全套件适配**：支持 WPS 文字（`OpusApp/_WwG`）、WPS 表格（`XLMAIN/EXCEL7`）、WPS 演示（`PP12FrameClass/mdiClass`）与整合模式容器（`Prometheus`），支持同窗口多标签页同名文件切换与 8.3 短路径长路径展开。

## [1.0.0] - 2026-12-17
### Added
- 首个正式版发布：支持 Microsoft Word / Excel / PowerPoint 桌面版，`Ctrl+S` 保存确认后鼠标旁不抢焦点浮窗一键复制 `CF_HDROP` 文件到剪贴板，单实例、离线零联网、按需配置持久化与可选开机自启。
