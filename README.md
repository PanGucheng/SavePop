# SavePop

> **按 `Ctrl+S` 保存完文档，立刻把文件本身放进剪贴板——直接去聊天框或文件夹 `Ctrl+V`。**

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: Windows 11 / 10 x64](https://img.shields.io/badge/Platform-Windows%2011%20%2F%2010%20x64-0078D6.svg)](#运行环境)
[![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8%20(~168%20KB)-512BD4.svg)](#从源码构建)

---

## 为什么做 SavePop（解决什么痛点）

日常办公中有一个极高频、却一直很割裂的小动作：

1. 在 Word / Excel / PowerPoint / WPS 或 Edge 批注完一份本地 PDF，顺手按下 `Ctrl+S` 保存；
2. 接下来想把这份刚改好的文件发给微信、QQ、钉钉、飞书、Teams 或拷贝到另一个目录；
3. 但你手里只有刚保存好的编辑窗口——于是不得不**切回桌面或打开资源管理器 → 层层点进文件夹 → 在一堆相似文件名里找对那一份 → 右键复制 / 拖进聊天框**；
4. 如果同时开了两份不同目录的同名文档（例如 `报告.docx`），还很容易拿错旧版本。

**SavePop 把这整套繁琐步骤压缩成一个自然连贯的动作：**

```
编辑完成 → 按 Ctrl+S → 点击鼠标旁浮窗（或直接顺手按 Ctrl+C） → 切到聊天框 / 文件夹按 Ctrl+V
```

不改变你原本的任何保存习惯，也不需要记复杂快捷键，刚保存完就能把**文件本身**（与资源管理器 `Ctrl+C` 完全一致的 `CF_HDROP` 格式）直接粘贴发送。

---

## 核心特性

- **多办公软件原生支持**：
  - **Microsoft Office**：Word、Excel、PowerPoint 桌面版
  - **WPS Office**：WPS 文字、表格、演示（完整支持同窗口多标签页切换与整合模式）
  - **Microsoft Edge**：本地 PDF 文件（支持批注原地保存后直接复制，自动过滤网页 `http/https` 标签与地址栏编辑态）
- **极速、零打扰的浮窗交互**：
  - **瞬时弹出 + 25 ms 轻淡出**，完全不抢占编辑窗口焦点；
  - 鼠标悬停暂停倒计时，点浮窗外任意位置 / 按 `Esc` / 继续打字 / 切换窗口即刻隐藏；
  - 支持 **小图标模式**（`36 × 36 DIP` 紧凑圆角图标）与 **复制反馈动画**（`轻环绘勾` / `轻盈浮现` / `关闭`）；
  - 自适应 Windows 深色/浅色主题、高 DPI 缩放与多显示器屏幕边界翻转。
- **手不离键盘的快捷流**：
  - 浮窗显示期间支持直接按 **`Ctrl+C` 复制文件**（托盘可开关，默认开启），并可选「有选区时 `Ctrl+C` 也复制文件」。
- **绝不猜路径、绝不复制错文件**：
  - 通过独立 STA 线程调用 Windows 原生 `AccessibleObjectFromWindow`（`OBJID_NATIVEOM`）与 Edge UI Automation（`OmniboxViewViews`）读取真实路径，**不凭窗口标题或最近记录猜路径**；
  - 严格区分不同目录下的同名文件，自动展开 8.3 短路径，忽略纯云端在线地址；
  - 确认保存完成后才弹窗，点击/快捷复制前二次核对窗口、文档身份、保存状态与本地文件可读性，剪贴板被占用时自动短暂重试并提示。
- **极致轻量、原生、完全离线**：
  - 基于 Windows 10 / 11 系统内置的 **.NET Framework 4.8**，**单文件 `SavePop.exe` 仅约 `168 KB`**（免安装、无需下载任何运行库、无需解压临时文件、无需管理员权限）；
  - 纯原生 Win32 托盘图标（`Shell_NotifyIconW`，支持资源管理器重启自动恢复）与 Windows 11 原生弹出菜单（`TrackPopupMenuEx`）；
  - **0 联网、0 遥测、0 按键记录**，不修改任何 Office / WPS / 浏览器配置，仅在修改设置后按需写入 `%LocalAppData%\SavePop\settings.json`；
  - 空闲 CPU 实测 `< 0.02%`，空闲工作集实测 **`6.4 MB`**。

---

## 快速开始

1. 前往 [Releases](https://github.com/PanGucheng/SavePop/releases) 下载最新版的 **`SavePop.exe`**。
2. 双击运行，程序自动驻留在系统托盘区（无主窗口）。
3. 在 Word / Excel / PowerPoint / WPS 或 Edge 本地 PDF 中按 `Ctrl+S`，保存完成后点击鼠标旁的「复制文件」（或顺手按 `Ctrl+C`），再去文件夹或聊天窗口按 `Ctrl+V` 即可。

更多托盘选项与细节说明请参阅 [使用说明](docs/USAGE.md)，实机验收数据与已知边界请参阅 [验收报告](docs/VERIFICATION.md)。

---

## 运行环境

- Windows 11 x64 / Windows 10 x64（使用系统自带的 `.NET Framework 4.8`，无需额外安装任何运行库或 SDK）

---

## 从源码构建

开发环境仅需 [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)（通过 NuGet 自动获取 `.NET Framework 4.8` 官方参考程序集，无需另装旧版 Developer Pack）：

```powershell
# 编译解决方案（Core/Adapters 双目标 net48 + net10.0-windows，App 输出 net48 单文件 EXE）
dotnet build SavePop.slnx -c Release

# 运行核心单元测试
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/test-office.ps1

# 如本机安装了 Microsoft Office / WPS / Edge，可加参数运行真机集成测试
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/test-office.ps1 -IncludeOfficeIntegration -IncludeWpsIntegration -IncludeEdgeIntegration

# 构建真正单文件 dist/SavePop.exe（~168 KB，无多余 DLL）
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
```

---

## 技术实现概览

- **语言与框架**：C#、.NET Framework 4.8（x64）、WPF + 原生 Win32 互操作（零 WinForms、零第三方运行库依赖）
- **输入与窗口监听**：Windows Raw Input（键盘 + 鼠标，只观察不拦截）与 `SetWinEventHook`
- **文档识别**：独立 STA 线程通过 `oleacc.dll` (`AccessibleObjectFromWindow` / `OBJID_NATIVEOM`) 获取 Office / WPS 原生对象模型，通过 UI Automation 缓存 `OmniboxViewViews` 获取 Edge 本地 PDF 路径
- **剪贴板写入**：Win32 `OpenClipboard` + `CF_HDROP` + `Preferred DropEffect (DROPEFFECT_COPY)`，与资源管理器复制行为一致
- **托盘与菜单**：纯 Win32 `Shell_NotifyIconW`（支持 `TaskbarCreated` 自动重建）+ `TrackPopupMenuEx`（自适应 Windows 11 原生深浅色主题）

---

## 开发者与开源协议

<table>
  <tr>
    <td align="center" width="76">
      <a href="https://github.com/PanGucheng">
        <img src="assets/cider-avatar.jpg" width="52" height="52" alt="Cider" />
      </a>
    </td>
    <td>
      <strong>Cider</strong>（<a href="https://github.com/PanGucheng">@PanGucheng</a>）<br />
      开源仓库：<a href="https://github.com/PanGucheng/SavePop">https://github.com/PanGucheng/SavePop</a><br />
      开源协议：<a href="LICENSE">MIT License</a>
    </td>
  </tr>
</table>
