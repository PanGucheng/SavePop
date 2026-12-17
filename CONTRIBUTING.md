# 贡献指南 / Contributing to SavePop

欢迎为 SavePop 提交 Issue 和 Pull Request！

## 项目结构

```text
src/
├── SavePop.Core/       # 核心模型、保存监听状态机、剪贴板服务、配置持久化、多语言文案
├── SavePop.Adapters/   # Win32 Raw Input、窗口钩子、独立 STA 线程与各软件适配器 (IDocumentAdapter)
└── SavePop.App/        # WPF 浮窗、关于窗口、原生 Win32 托盘与入口装配（.NET Framework 4.8 单文件）
tests/
└── SavePop.Core.Tests/ # xUnit 核心单元测试与本机 Office / WPS / Edge 集成测试
```

## 本地构建与测试

开发环境需要 [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)（无需额外安装 .NET Framework 4.8 Developer Pack，构建时自动通过 NuGet 拉取参考程序集）：

```powershell
# 编译解决方案（Core/Adapters 同时编译 net48 与 net10.0-windows）
dotnet build SavePop.slnx -c Release

# 运行快速单元测试（不启动办公软件）
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/test-office.ps1

# 打包单文件 dist/SavePop.exe
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
```

## 如何适配一款新软件

SavePop 遵循以下核心原则：
1. **绝不凭窗口标题或最近记录猜路径**，必须能获取当前活动文档的真实本地路径；
2. **零侵入、离线运行**，不修改目标软件配置，不注入 DLL，不记录键盘输入；
3. **无残留清理**，若涉及 COM 对象，必须在独立 STA 线程调用并及时释放 RCW。

新增适配步骤：
1. 在 `src/SavePop.Core/Models/DocumentModels.cs` 的 `OfficeAppKind` 中新增枚举值；
2. 在 `src/SavePop.Adapters/Office/` 中实现 `IDocumentAdapter`；
3. 在 `src/SavePop.App/App.xaml.cs` 中注册该适配器；
4. 在 `tests/SavePop.Core.Tests/` 中补充路径解析与核心逻辑单元测试。
