# SavePop v1.2.0 验收与测试报告

- **测试日期**：2026-12-17
- **测试环境**：Windows 11 专业版 x64，16 逻辑核心，.NET SDK 10.0.405，Microsoft Office 家庭和学生版 2021 x64（Word / Excel / PowerPoint），WPS 商业版 12.1.0.29690（文字 / 表格 / 演示），Microsoft Edge
- **发布产物**：`dist/SavePop.exe`（win-x64 自包含单文件，`PublishSingleFile=true`，`IncludeNativeLibrariesForSelfExtract=true`，`PublishTrimmed=false`）

---

## 1. 自动化与本机集成测试结果

| 测试套件 | 测试数 | 结果 | 覆盖范围 |
| --- | --- | --- | --- |
| `LocalPathValidatorTests` | 11 | 全部通过 | 本地路径、UNC 路径、中文与空格路径、未保存文档名、纯云端 `http/https/file` URL 过滤、文件可读性与缺失检查 |
| `SaveMonitorCoordinatorTests` | 12 | 全部通过 | 修改文档等待 `Saved=true` 与 `BackgroundSavingStatus=0`、无修改按 `Ctrl+S` 直接确认、首次另存为及取消、保存失败超时不弹窗、连续 `Ctrl+S` 丢弃旧请求并刷新、切换窗口/点击外部/`Esc`/打字隐藏、非目标软件忽略、点击二次核对、`Ctrl+C` 快捷复制与有选区接管/放行开关 |
| `SettingsAndGuardsTests` | 3 | 全部通过 | 首次默认加载不创建配置文件、全部设置项（含 `CtrlCCopyEnabled` / `CtrlCOverrideSelection` / `CompactIconMode` / `CopyFeedbackAnimation`）持久化回读与非法值纠偏、命名 Mutex 单实例拦截与释放恢复 |
| `ClipboardServiceTests` | 4 | 全部通过 | 中文与空格路径 `CF_HDROP` + `Preferred DropEffect (DROPEFFECT_COPY=1)` 写入与回读、缺失文件拒绝、剪贴板短暂被占用自动重试成功、剪贴板持续占用返回 `Busy` |
| `EdgePdfTests` | 16 | 全部通过 | Edge 地址栏去协议/`%20` 反解码/`#page=` 锚点剥离/字面 `%` 容错、网页与非 PDF 过滤、本地 PDF 写入稳定等待与另存为对话框抑制 |
| `OfficeWordP1IntegrationTests` | 1 | 通过 | 真机 Word 2021：3 窗口同目录/不同中文空格目录**同名** `同名 报告.docx` + 未保存文档识别、修改保存状态、`< 200 ms` 复制与粘贴字节一致性、退出零残留 |
| `OfficeExcelAndPptP4IntegrationTests` (Excel) | 1 | 通过 | 真机 Excel 2021：双实例不同目录**同名** `同名 报表.xlsx` + 未保存工作簿识别、修改保存状态、`< 200 ms` 复制与粘贴字节一致性、退出零残留 |
| `OfficeExcelAndPptP4IntegrationTests` (PowerPoint) | 1 | 通过 | 真机 PowerPoint 2021：3 窗口不同目录**同名** `同名 汇报.pptx` + 未保存演示文稿识别（`mdiClass`）、修改保存状态、`< 200 ms` 复制与粘贴字节一致性、退出零残留 |
| `WpsIntegrationTests` (WPS 文字 / 表格 / 演示) | 3 | 通过 | 真机 WPS 12.1：同窗口多标签页同名切换、8.3 短路径展开、`XLMAIN/EXCEL7` 与 `PP12FrameClass/mdiClass` 识别、修改保存状态与剪贴板粘贴字节一致性 |
| `EdgePdfIntegrationTests` | 1 | 通过 | 真机 Microsoft Edge：独立配置文件打开中文空格路径本地 PDF，`OmniboxViewViews` 读取与长路径还原、`< 200 ms` 复制与粘贴字节一致性 |
| **合计** | **53** | **53/53 通过** | **0 失败，0 跳过，0 编译警告** |

---

## 2. 发布版运行时实测数据 (`dist/SavePop.exe`)

| 验收指标 | 计划目标 | 实测结果 | 判定 |
| --- | --- | --- | --- |
| 发布形态 | 单文件 `dist/SavePop.exe` | 单个 EXE 文件（~72 MB），无散落 DLL/PDB | 达标 |
| 无主窗口启动 | 托盘驻留、无主窗口 | `MainWindowHandle = 0`，原生 Win11 托盘菜单正常弹出 | 达标 |
| 首次启动零配置写入 | 仅在修改设置后写入本地配置 | 首次启动后未创建 `%LocalAppData%\SavePop\settings.json` | 达标 |
| 重复启动单实例 | 单实例，不开启多个进程 | 第二个实例快速退出（`ExitCode = 0`），活跃进程数保持为 `1` | 达标 |
| 平均空闲 CPU | `< 0.5%` | **0.0000%**（5 秒采样，16 逻辑核心，`cpuDelta = 0.0000s`） | 达标 |
| 空闲工作集 | 尽量 `< 100 MB` | **7.26 MB**（私有内存 `88.84 MB`） | 达标 |
| 正常复制响应 | `< 200 ms` | Word / Excel / PowerPoint / WPS / Edge PDF 实测均 `< 200 ms` | 达标 |
| 无主动网络请求 | 运行期间无网络请求 | 活跃 TCP 连接 `0`，活跃 UDP 端点 `0` | 达标 |
| 退出清理 | 无残留进程，不关闭办公软件 | 停止后剩余 `SavePop` 进程 `0`，集成测试零残留进程 | 达标 |

---

## 3. 已知限制与设计说明

1. **PowerPoint 2021 与 WPS 演示原生对象模型**：实测均暴露在 `mdiClass` 子窗口上（WPS 演示顶层类名为 `PP12FrameClass`）；适配器已同时兼容 `mdiClass`（优先）与旧版 `paneClassDC`。
2. **Excel 同名文件引擎限制**：单个 `EXCEL.EXE` 进程本身不允许同时打开两个同名工作簿；跨独立 `EXCEL.EXE` 实例打开不同目录同名工作簿时，SavePop 可准确按窗口句柄与真实 `FullName` 区分。
3. **Edge 本地 PDF 状态限制**：Edge 内置 PDF 查看器未向原生 UIA 暴露保存按钮或脏状态，因此通过 `OmniboxViewViews` 缓存读取真实本地路径并结合短暂稳定等待 + 文件锁/修改时间沉降检测 + 另存为对话框排除来判断；纯网页 `https://` PDF 不触发。
4. **单文件首次解压**：因启用 `IncludeNativeLibrariesForSelfExtract=true`，单文件 EXE 首次运行时会将少量原生依赖解压至系统临时目录（`%TEMP%\.net\SavePop`），属 .NET 单文件自包含正常机制。

---

## 4. 未实测项目（需独立环境补充验证）

- [ ] **未安装 .NET SDK 的洁净 Windows 11 机器实测**：当前本机已全局安装 `.NET 10 SDK`，虽已使用 `--self-contained true` 发布并验证运行，尚未在无 SDK 的独立机器上做实机启动测试。
- [ ] **物理多显示器混合 DPI 实机边界测试**：已按物理像素 + `GetDpiForMonitor` 实现跨屏边缘翻转逻辑，当前本机为单屏环境，尚未在物理双屏不同缩放比下实机目测。
