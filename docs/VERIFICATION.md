# SavePop v1.1 验收与测试报告

- **测试日期**：2026-12-17
- **测试环境**：Windows 11 专业版 x64，16 逻辑核心，.NET SDK 10.0.405，Microsoft Office 家庭和学生版 2021 x64（Word / Excel / PowerPoint），WPS 商业版 12.1.0.29690（文字 / 表格 / 演示）
- **发布产物**：`dist/SavePop.exe`（win-x64 自包含单文件，`PublishSingleFile=true`，`IncludeNativeLibrariesForSelfExtract=true`，`PublishTrimmed=false`）

---

## 1. 自动化与本机 Office 2021 集成测试结果

执行命令：`dotnet test SavePop.slnx -c Release`

| 测试套件 | 测试数 | 结果 | 覆盖范围 |
| --- | --- | --- | --- |
| `LocalPathValidatorTests` | 11 | 全部通过 | 本地路径、UNC 路径、中文与空格路径、未保存文档名、纯云端 `http/https/file` URL 过滤、文件可读性与缺失检查 |
| `SaveMonitorCoordinatorTests` | 10 | 全部通过 | 修改文档等待 `Saved=true` 与 `BackgroundSavingStatus=0`、无修改按 `Ctrl+S` 直接确认、首次另存为（经过 Owned Dialog/COM Busy 与打字不误取消）、首次另存为取消、保存失败超时不弹窗、连续 `Ctrl+S` 丢弃旧请求并刷新、切换窗口取消任务并隐藏、非目标软件忽略、点击二次核对（修改/切换/丢失/剪贴板忙）、`Esc` 与打字立即隐藏 |
| `SettingsAndGuardsTests` | 3 | 全部通过 | 首次默认加载不创建配置文件、修改后写入并回读及非法时长纠偏、命名 Mutex 单实例拦截与释放恢复 |
| `ClipboardServiceTests` | 4 | 全部通过 | 中文与空格路径 `CF_HDROP` + `Preferred DropEffect (DROPEFFECT_COPY=1)` 写入与回读、缺失文件拒绝、剪贴板短暂被占用自动重试成功、剪贴板持续占用返回 `Busy` |
| `OfficeWordP1IntegrationTests` | 1 | 通过 | 真机 Word 2021：同时打开 3 个窗口（两个不同中文/空格目录下的**同名** `同名 报告.docx` + 1 个未保存文档），通过 `_WwG` + `AccessibleObjectFromWindow(OBJID_NATIVEOM)` 准确区分路径与身份；修改→`Saved=false`→保存→`Saved=true`；剪贴板复制延迟 < 200ms 且粘贴后字节级一致；退出后零残留 `WINWORD` 进程 |
| `OfficeExcelAndPptP4IntegrationTests` (Excel) | 1 | 通过 | 真机 Excel 2021：双实例同时打开不同中文/空格目录下的**同名** `同名 报表.xlsx` + 1 个未保存工作簿，通过 `EXCEL7` + `OBJID_NATIVEOM` 准确区分；修改/保存状态流转；剪贴板复制延迟 < 200ms 且粘贴后字节级一致；退出后零残留 `EXCEL` 进程 |
| `OfficeExcelAndPptP4IntegrationTests` (PowerPoint) | 1 | 通过 | 真机 PowerPoint 2021：同时打开 3 个窗口（不同中文/空格目录下的**同名** `同名 汇报.pptx` + 1 个未保存演示文稿），通过 `mdiClass` + `OBJID_NATIVEOM` 准确区分；修改/保存状态流转；剪贴板复制延迟 < 200ms 且粘贴后字节级一致；退出后零残留 `POWERPNT` 进程 |
| `WpsIntegrationTests` (WPS 文字) | 1 | 通过 | 真机 WPS 12.1：同窗口多标签页打开不同中文/空格目录下的**同名** `同名 报告.docx`，按 Z-Order 准确识别当前激活标签并跟随标签切换；自动展开 WPS 返回的 8.3 短路径为长路径；修改/保存状态、未保存文档识别及 `< 200ms` 剪贴板粘贴字节一致性全部通过 |
| `WpsIntegrationTests` (WPS 表格) | 1 | 通过 | 真机 WPS 12.1：`XLMAIN` + `EXCEL7` 识别真实路径、修改/保存状态、未保存工作簿及剪贴板复制粘贴字节一致性通过 |
| `WpsIntegrationTests` (WPS 演示) | 1 | 通过 | 真机 WPS 12.1：`PP12FrameClass` + `mdiClass` 识别真实路径、修改/保存状态、未保存演示文稿及剪贴板复制粘贴字节一致性通过 |
| **合计** | **34** | **34/34 通过** | **0 失败，0 跳过，0 编译警告** |

---

## 2. 发布版运行时实测数据 (`dist/SavePop.exe`)

| 验收指标 | 计划目标 | 实测结果 | 判定 |
| --- | --- | --- | --- |
| 发布形态 | 单文件 `dist/SavePop.exe` | 单个 EXE 文件，`71.99 MB`，无散落 DLL/PDB | 达标 |
| 无主窗口启动 | 托盘驻留、无主窗口 | `MainWindowHandle = 0`，进程稳定驻留 | 达标 |
| 首次启动零配置写入 | 仅在修改设置后写入本地配置 | 首次启动后未创建 `%LocalAppData%\SavePop\settings.json` | 达标 |
| 重复启动单实例 | 单实例，不开启多个进程 | 第二个实例快速退出（`ExitCode = 0`），活跃进程数保持为 `1` | 达标 |
| 平均空闲 CPU | `< 0.5%` | **0.0000%**（5 秒采样，16 逻辑核心，`cpuDelta = 0.0000s`） | 达标 |
| 空闲工作集 | 尽量 `< 100 MB` | **7.26 MB**（私有内存 `88.84 MB`） | 达标 |
| 正常复制响应 | `< 200 ms` | Word / Excel / PowerPoint 实测均 `< 200 ms` | 达标 |
| 无主动网络请求 | 运行期间无网络请求 | 活跃 TCP 连接 `0`，活跃 UDP 端点 `0` | 达标 |
| 退出清理 | 无残留进程，不关闭 Office | 停止后剩余 `SavePop` 进程 `0`，Office 集成测试结束后零残留 Office 进程 | 达标 |

---

## 3. 已知限制与设计说明

1. **PowerPoint 2021 原生对象模型窗口类**：实测 Office 2021 PowerPoint 将 `DocumentWindow` 的 `OBJID_NATIVEOM` 暴露在 `mdiClass` 子窗口上而非旧版 `paneClassDC`。适配器已同时兼容 `mdiClass`（优先）与 `paneClassDC`（回退）。
2. **Excel 同名文件引擎限制**：单个 `EXCEL.EXE` 进程本身不允许同时打开两个同名工作簿（即使位于不同目录）；跨独立 `EXCEL.EXE` 实例打开不同目录同名工作簿时，SavePop 可准确按窗口句柄与真实 `FullName` 区分。
3. **纯云端路径不弹窗**：若 Office 文档的 `FullName` 为 `http://` / `https://` 等纯云端地址而非本地磁盘或 UNC 路径，按设计不猜测本地路径、不触发弹窗。
4. **单文件首次解压**：因启用 `IncludeNativeLibrariesForSelfExtract=true`，单文件 EXE 首次运行时会将少量原生依赖解压至系统临时目录（`%TEMP%\.net\SavePop`），属 .NET 单文件自包含正常机制。
5. **WPS 多标签页与 8.3 短路径**：WPS 同窗口多标签页下多个 `_WwG` 均返回 `IsWindowVisible=true`，实测通过 `EnumChildWindows` Z-Order 首位即可准确锁定当前激活标签，并在点击前再次核对 `DocumentIdentity` 防止切标签误复制；WPS 返回的 8.3 短路径（如 `PANGUC~1`）已通过 `GetLongPathNameW` 自动规范化为完整长路径。
6. **Edge 本地 PDF 实机探测结论（待定是否纳入 v1.2）**：本机 Edge 实测可通过 Windows UI Automation 定位语言无关控件 `ClassName=OmniboxViewViews` 读取当前活动标签页地址（耗时约 116ms，需对 `%20` 等 URL 编码做反解码并检查 `HasKeyboardFocus=false` 避开编辑地址栏）；Edge 打开本地 PDF 时允许共享读取；但 Edge 内置 PDF 查看器未向原生 UIA 暴露保存按钮/脏状态，无法像 Office/WPS COM 那样精确读取 `Saved` 属性。

---

## 4. 未实测项目（需人工/独立环境补充验证）

按计划要求，以下未在本机自动化流程中直接实测的项目明确标注如下：

- [ ] **未安装 .NET SDK 的洁净 Windows 11 机器实测**：当前本机已全局安装 `.NET 10 SDK`，虽已使用 `--self-contained true` 发布并验证运行，但尚未在无 SDK 的独立机器上做实机启动测试。
- [ ] **聊天软件真实输入框粘贴附件预览**：已在本地文件夹通过剪贴板 `CF_HDROP` + `DROPEFFECT_COPY` 路径验证复制粘贴与字节一致性，尚未在微信/QQ/钉钉/飞书等具体聊天客户端输入框中做人工 `Ctrl+V` 附件预览实测。
- [ ] **人工交互式视觉与边界测试**：包括系统深色/浅色主题切换观感、物理多显示器混合 DPI（如 100% + 150%/200%）屏幕边缘翻转定位、人工操作 Office 另存为对话框完成/取消、以及真实按键期间不抢焦点体感，建议由使用者运行 `dist/SavePop.exe` 后直接体验复核。
