# SavePop

> **按 `Ctrl+S` 保存完文档，立刻把文件本身放进剪贴板——直接去聊天框或文件夹 `Ctrl+V`。**

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: Windows 11 x64](https://img.shields.io/badge/Platform-Windows%2011%20%2F%2010%20x64-0078D6.svg)](#运行环境)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4.svg)](#从源码构建)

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
- **轻量、原生、完全离线**：
  - 单个自包含 EXE，双击即用，原生 Windows 11 托盘菜单，单实例无主窗口，无需安装 .NET 运行库，无需管理员权限；
  - **0 联网、0 遥测、0 按键记录**，不修改任何 Office / WPS / 浏览器配置，仅在修改设置后按需写入 `%LocalAppData%\SavePop\settings.json`；
  - 空闲 CPU 实测 `0.00%`，空闲工作集 `< 10 MB`。

---

## 快速开始

1. 前往 [Releases](https://github.com/PanGucheng/SavePop/releases) 下载最新版的 **`SavePop.exe`**。
2. 双击运行，程序自动驻留在系统托盘区（无主窗口）。
3. 在 Word / Excel / PowerPoint / WPS 或 Edge 本地 PDF 中按 `Ctrl+S`，保存完成后点击鼠标旁的「复制文件」（或顺手按 `Ctrl+C`），再去文件夹或聊天窗口按 `Ctrl+V` 即可。

更多托盘选项与细节说明请参阅 [使用说明](docs/USAGE.md)，实机验收数据与已知边界请参阅 [验收报告](docs/VERIFICATION.md)。

---

## 运行环境

- Windows 11 x64 / Windows 10 x64
- 使用发布版单文件 `SavePop.exe` **不需要**安装 .NET SDK 或额外运行库

---

## 从源码构建

开发环境需要 [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)：

```powershell
# 编译解决方案
dotnet build SavePop.slnx -c Release

# 运行核心单元测试
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/test-office.ps1

# 如本机安装了 Microsoft Office / WPS，可加参数运行真机集成测试
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/test-office.ps1 -IncludeOfficeIntegration -IncludeWpsIntegration

# 打包 win-x64 自包含单文件至 dist/SavePop.exe
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
```

---

## 技术实现概览

- **语言与框架**：C#、.NET 10、WPF + Win32 原生互操作
- **输入与窗口监听**：Windows Raw Input（键盘 + 鼠标，只观察不拦截）与 `SetWinEventHook`
- **文档识别**：独立 STA 线程通过 `oleacc.dll` (`AccessibleObjectFromWindow` / `OBJID_NATIVEOM`) 获取 Office / WPS 原生对象模型，通过 UI Automation 缓存 `OmniboxViewViews` 获取 Edge 本地 PDF 路径
- **剪贴板写入**：Win32 `OpenClipboard` + `CF_HDROP` + `Preferred DropEffect (DROPEFFECT_COPY)`，与资源管理器复制行为一致
- **托盘菜单**：Win32 `TrackPopupMenuEx` + `uxtheme` 自适应 Windows 11 原生深浅色弹出菜单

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
