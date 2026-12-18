<p align="center">
  <img src="assets/savepop-icon.png" width="76" height="76" alt="SavePop" />
</p>

<h1 align="center">SavePop</h1>

<p align="center">
  <strong>简体中文</strong> · <a href="README_EN.md">English</a> · <a href="https://pangucheng.github.io/SavePop/">官网与下载页</a>
</p>

<p align="center">
  <strong>按 <code>Ctrl+S</code> 保存完文档，再按 <code>Ctrl+C</code> 或单击按钮立刻把文件本身放进剪贴板——直接去聊天框或文件夹 <code>Ctrl+V</code>。</strong>
</p>

<p align="center">
  <a href="https://github.com/PanGucheng/SavePop/actions/workflows/ci.yml">
    <img src="https://github.com/PanGucheng/SavePop/actions/workflows/ci.yml/badge.svg" alt="CI" />
  </a>
  <a href="https://github.com/PanGucheng/SavePop/releases/latest">
    <img src="https://img.shields.io/badge/Release-v1.4.0%20(~170%20KB)-2563EB.svg" alt="Latest Release" />
  </a>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-16A34A.svg" alt="License: MIT" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%2011%20%2F%2010%20x64-0078D6.svg" alt="Platform" />
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8%20内置免安装-512BD4.svg" alt=".NET Framework 4.8" />
</p>

<p align="center">
  <img src="assets/demo.gif" width="760" alt="SavePop 操作演示：Ctrl+S 保存 → Ctrl+C 或点击浮窗复制 → Ctrl+V 粘贴文件" />
</p>

---

## 为什么做 SavePop（解决什么痛点）

日常办公中有一个极高频、却一直很割裂的小动作：

1. 在 Word / Excel / PowerPoint / WPS 或 Edge 批注完一份本地 PDF，顺手按下 `Ctrl+S` 保存；
2. 接下来想把这份刚改好的文件发给微信、QQ、钉钉、飞书、Teams 或拷贝到另一个目录；
3. 但你手里只有刚保存好的编辑窗口——于是不得不**切回桌面或打开资源管理器 → 层层点进文件夹 → 在一堆相似文件名里找对那一份 → 右键复制 / 拖进聊天框**；
4. 如果同时开了两份不同目录的同名文档（例如 `报告.docx`），还很容易拿错旧版本。

**SavePop 把这整套繁琐步骤压缩成一个自然连贯的动作：**

```
编辑完成 → 按 Ctrl+S → 按 Ctrl+C 或单击鼠标旁浮窗 → 切到聊天框 / 文件夹按 Ctrl+V
```

不改变你原本的任何保存习惯，也不需要记复杂快捷键，刚保存完就能把**文件本身**（与资源管理器 `Ctrl+C` 完全一致的 `CF_HDROP` 格式）直接粘贴发送。

---

## 浮窗外观预览

<p align="center">
  <img src="assets/popup-preview.png" width="760" alt="SavePop 浮窗效果预览（浅色/深色主题 · 常规模式/小图标模式）" />
</p>

---

## 使用指南

### 1. 下载与启动
1. 前往 [官网下载页](https://pangucheng.github.io/SavePop/) 或 [GitHub Releases](https://github.com/PanGucheng/SavePop/releases/latest) 下载单文件 **`SavePop.exe`**（仅约 `175 KB`，无需安装、无需额外下载运行库）。
2. 双击运行，程序无主窗口，自动驻留在系统托盘区（单实例运行，重复双击不会多开）。
   > **首次运行提示**：由于个人开源工具未购买商业代码签名证书，新下载首次双击时 Windows Defender SmartScreen 可能会提示「未知发布者」。点击 **「更多信息」→「仍要运行」**（或在文件右键 **属性 → 勾选「解除锁定」**）即可正常放行。所有 Release 均由 [GitHub Actions](.github/workflows/release.yml) 从本仓库公开源码自动构建。

### 2. 日常操作方式
- **键盘流（推荐）**：在受支持软件中按 `Ctrl+S` 保存 → 浮窗瞬时弹出 → 顺手再按一下 **`Ctrl+C`**，文件即刻写入剪贴板并播放绿色对勾反馈 → 切到聊天框或文件夹按 **`Ctrl+V`** 发送/粘贴。
- **鼠标流**：按 `Ctrl+S` 保存后，直接单击鼠标右下方的「**复制文件**」按钮（悬停时自动暂停倒计时，不抢占文档输入焦点）。
- **随时隐藏**：若本次不想复制，点击浮窗外任意位置、按 `Esc`、继续打字或切换窗口都会立刻轻淡出隐藏。
- **新建文档首次保存**：按 `Ctrl+S` 弹出「另存为」对话框时，SavePop 会静默等待你选定位置并完成保存后再弹窗；若取消另存为或保存失败，不会误弹。

### 3. 托盘菜单说明
右键点击系统托盘中的 SavePop 蓝色图标（原生 Windows 11 弹出菜单），可按需调节：

| 菜单项 | 默认值 | 说明 |
| --- | --- | --- |
| **启用保存弹窗** | 开启 | 一键开启或暂停监听弹窗 |
| **弹窗时 Ctrl+C 复制** | 开启 | 浮窗亮起期间按 `Ctrl+C` 直接复制当前文档文件 |
| **有选区时 Ctrl+C 也复制文件** | 开启 | 弹窗期间即使有选中文字/对象也由 `Ctrl+C` 复制文件；取消勾选后，Word / WPS 文字 / PPT 有选区时自动放行原软件复制文本 |
| **小图标模式** | 关闭 | 隐藏文字，切换为 `36 × 36 DIP` 紧凑纯图标浮窗 |
| **复制反馈动画** | 轻环绘勾 | 可选 `轻环绘勾`（外环扫过与细勾同步绘出）、`轻盈浮现` 或 `关闭` |
| **显示时长** | 3 秒 | 可选 `2 秒` / `3 秒` / `5 秒` / `10 秒` |
| **语言 / Language** | 跟随系统 | 支持 `跟随系统`、`简体中文`、`English` 实时切换 |
| **开机自动启动** | 关闭 | 仅写入当前用户注册表自启项，无需管理员权限 |

> 所有设置仅在你主动修改后写入 `%LocalAppData%\SavePop\settings.json`，默认运行零配置落盘。更多详情见 [使用说明](docs/USAGE.md)、[验收报告](docs/VERIFICATION.md) 与 [变更日志](CHANGELOG.md)。

---

## 支持软件与核心特性

- **多办公软件原生支持**：
  - **Microsoft Office**：Word、Excel、PowerPoint 桌面版
  - **WPS Office**：WPS 文字、表格、演示（完整支持同窗口多标签页切换与整合模式）
  - **Microsoft Edge**：本地 PDF 文件（支持批注原地保存后直接复制，自动过滤 `http/https` 网页标签与地址栏编辑态）
- **极速、零打扰浮窗**：
  - 瞬时弹出 + `25 ms` 轻淡出，不抢焦点，自适应 Windows 深色/浅色主题、高 DPI 缩放与多显示器屏幕边界翻转。
- **绝不猜路径、绝不复制错文件**：
  - 独立 STA 线程调用 Windows 原生 `AccessibleObjectFromWindow`（`OBJID_NATIVEOM`）与 Edge UI Automation（`OmniboxViewViews` 缓存）读取真实路径，**不凭窗口标题或最近记录猜路径**；
  - 严格区分不同目录下的同名文件，自动展开 8.3 短路径，忽略纯云端在线地址；
  - 复制前二次核对窗口、文档身份、保存状态与本地文件可读性，剪贴板被占用时自动短暂重试并提示。
- **极致轻量、完全离线**：
  - 基于 Windows 10 / 11 系统自带的 **.NET Framework 4.8**，单文件仅约 **`170 KB`**，零多余 DLL、零临时目录解压；
  - 纯原生 Win32 托盘图标（`Shell_NotifyIconW`，支持资源管理器重启自动恢复）与 Windows 11 原生弹出菜单；
  - **0 联网、0 遥测、0 按键记录**，不修改任何办公软件配置；空闲 CPU `< 0.02%`，空闲工作集实测 **`6.4 MB`**。

---

## 后续路线图

- [x] Microsoft Word / Excel / PowerPoint 桌面版
- [x] WPS 文字 / 表格 / 演示（多标签页 & 整合容器）
- [x] Microsoft Edge 本地 PDF
- [x] 键盘流 `Ctrl+C` 快捷复制、小图标模式、轻环绘勾动画、中英双语
- [ ] 探索更多本地文档 / PDF 工具的安全无侵入适配（欢迎在 [Issues](https://github.com/PanGucheng/SavePop/issues) 提建议或参阅 [CONTRIBUTING.md](CONTRIBUTING.md) 提交 PR）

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

# 构建真正单文件 dist/SavePop.exe（~170 KB，无多余 DLL）
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
```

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
