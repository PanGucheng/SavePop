# SavePop 开发计划

按[需求说明](README.md)实施。当前只做环境准备与文档归档，后续收到开工指令再创建解决方案、代码、测试和构建脚本。

## 开发环境

- 项目位于 E:\SavePop，独立本地 Git 仓库，主分支 main。按阶段提交，不创建远程仓库。
- 本机 Windows 11 专业版 x64，Git 2.45.1，VS Code 1.150.0。采用系统范围安装的微软 .NET 10 SDK x64，通过 PATH 调用 dotnet，供其他项目复用。项目内不安装私有 SDK。
- 检查环境使用 dotnet --version、dotnet --list-sdks 和 where.exe dotnet。用户运行发布版不需要 SDK。
- 本机默认 Office 家庭和学生版 2021 x64，三个应用均已注册 COM。另有 WPS 商业版 12.1.0.29690 和 SumatraPDF。接口注册仅证明具备测试条件，仍需实际验证。

## 架构与实现

- C#、.NET 10、WPF，使用 Windows Forms NotifyIcon 管理托盘。解决方案 SavePop.slnx 下设置 App、Core、Adapters 三个项目，另设 tests、assets、docs、scripts、dist。开工时配置 Git 忽略构建产物、临时文件与发布目录。
- 使用 Windows Raw Input 识别 Ctrl+S，不占用快捷键，不拦截或模拟保存。只在受支持的前台窗口创建任务。记录窗口句柄、文档身份与请求序号，丢弃失效任务。
- IDocumentAdapter 负责识别窗口、解析当前文档、读取真实路径及确认保存状态。在独立 STA 线程处理 COM 调用，避免阻塞浮窗。
- 通过 AccessibleObjectFromWindow 和 OBJID_NATIVEOM 绑定前台 Office 窗口。Word 从 _WwG 获取 Document，Excel 从 EXCEL7 获取 Workbook，PowerPoint 从 paneClassDC 获取 Presentation。读取对应 FullName，不凭窗口标题或最近记录猜路径。
- 综合保存事件、Saved 属性、Word BackgroundSavingStatus 和本地文件可读性进行验证。普通保存最多等待 10 秒，首次另存为最多 120 秒。区分另存为对话框与切换其他文档。无修改时无需等待文件时间戳变化。无法确认时放弃弹窗。
- 浮窗不激活，点击后复核文档，使用 CF_HDROP 和复制效果写入系统剪贴板。退出时释放 COM 引用、输入监听和托盘图标，不关闭 Office。
- 发布 win-x64 自包含单文件，启用 PublishSingleFile 和 IncludeNativeLibrariesForSelfExtract，关闭裁剪以保留动态 COM 支持。运行时可将原生组件解压到系统临时目录。

## 里程碑

| 阶段 | 工作及验收 |
| --- | --- |
| P0 准备 | 本次建立仓库、归档文档、验证全局 SDK。开工后再建立解决方案并验证编译 |
| P1 技术验证 | 用独立样本文档验证 Word 多窗口、重名文件、剪贴板粘贴，形成 v0.1 |
| P2 保存监听 | 验证手动保存、无修改、首次另存为、取消、失败与连续触发 |
| P3 交互 | 完成浮窗、托盘、单实例、设置持久化与可选自启 |
| P4 扩展 | 适配 Excel、PowerPoint，逐项重复 Word 验收 |
| P5 测试 | xUnit 自动化测试加本机 Office 集成验证，记录性能与已知限制 |
| P6 发布 | 输出 dist/SavePop.exe 和使用说明，在未安装 SDK 的环境验证 v1.0 |

v1.1 适配 WPS 文字、表格、演示。v1.2 评估 SumatraPDF、VS Code。首版不加入压缩、转换或额外菜单。

## 验收标准

- 以独立测试文件覆盖需求表全部行为，包括中文和空格路径、不同目录同名文件、切换窗口、保存失败、剪贴板占用。不得修改用户原文档。
- 在资源管理器粘贴并核对文件内容，在可用聊天输入框验证附件预览，不发送消息。检查非目标软件 Ctrl+S、焦点保持、重复启动、退出清理、高 DPI 和多显示器。
- 性能目标为平均空闲 CPU 低于 0.5%，空闲工作集尽量低于 100 MB，确认保存后 300 毫秒内显示，正常复制响应在 200 毫秒内。运行期间无应用主动网络请求。未实测项目明确标注。

## 技术参考

[Windows Raw Input](https://learn.microsoft.com/en-us/windows/win32/inputdev/about-raw-input) · [Office 窗口对象](https://learn.microsoft.com/en-us/windows/win32/api/oleacc/nf-oleacc-accessibleobjectfromwindow) · [.NET 单文件发布](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview)
