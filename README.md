# WaferMapTool

基于 Windows WPF 的晶圆地图查看工具。

## 项目架构

- `Main` 采用轻量 MVVM 实现，无需额外框架。`App` 负责组装会话、对话框、窗口、地图适配器和 ViewModel。
- `MainWindowViewModel` 通过共享操作状态协调打开、保存、关闭和导出流程。配置、编辑、搜索、统计和对话框输入各有独立的 ViewModel。
- XAML 通过绑定连接状态与命令。`MainWindow.xaml.cs` 仅保留拖放、根据焦点分派快捷键、图例命中检测、侧栏计时和异步关闭衔接等视图行为。`WaferMapPresenter` 负责访问地图控件；`WpfEditCommitter` 在文件或方案操作前提交表格中尚未完成的输入。
- `Main/Services` 负责导出快照和后台操作。启动后台任务前，导出流程会捕获地图单元格、规则、显示选项和分类可见性；后台任务不会访问 UI 对象。
- `WaferMap` 是可复用的地图类库，其唯一的 UI 控件是 `WaferMapControl`。地图状态和操作通过 `IWaferMapSession` 以及公开的解析、渲染、规则、搜索、导入、导出和保存服务提供。

## 运行环境

- Windows 10 2004 版本（内部版本 19041）或更高版本
- .NET 10 桌面运行时（Desktop Runtime）

## 构建

```powershell
dotnet build .\WaferMapTool.sln -c Release
```

## 运行

```powershell
dotnet run --project .\src\Main\Main.csproj -c Release
```

## 支持的文本格式

- Classic：以 X/Y 文件头声明尺寸，后接由空白字符分隔的矩阵。
- RowData：以 COLCT/ROWCT 文件头声明尺寸，后接以 `RowData:` 开头的矩阵行。默认规则为：`___` 表示无芯片，`001` 表示良品（Pass），`$$$` 表示已挑芯片，不计入良品、坏品及良率统计。

保存 Classic 和 RowData 文件时，会在矩阵前写入可选的 `WaferMapToolRules` JSON 扩展头，用于还原各 Bin 的分类与统计规则；软件仍可打开不含该扩展头的旧文件。

良率仅使用参与良率计算的 Pass 数除以参与良率计算的非空芯片数；排除良率不会减少分类总数，全部排除时良率为 0%。

解析限制：每张地图最多包含 4,000,000 个单元格、67,108,864 个 UTF-16 字符和 65,536 种不同的 Bin 符号。分配矩阵内存前会检查这些限制；无效尺寸或符号数量超限会产生解析错误。RowData 文件头允许冒号两侧存在空白字符。这些解析限制不约束初始文件读取或 PNG 导出的内存占用。

配置无法读取或内容无效时，软件会使用默认配置，即使备份失败也能继续恢复。成功备份使用唯一文件名；备份失败时会提示原因，不会声称已生成备份。

## 回归验证

运行不依赖额外测试框架的边界回归程序（直接编译项目中的解析、模型和配置源代码）：

```powershell
dotnet run --project .\tests\BoundaryRegression -- .\samples\0514.txt .\samples\KQ06005_04.txt
```

验证内容包括真实文件锁下的配置恢复、备份保留、解析边界和两种样例格式。验证失败时返回非零退出码。应用解决方案仍仅包含两个正式项目。

在安装 .NET 桌面运行时的 Windows 环境中运行导出验证：

```powershell
dotnet run --project .\tests\ExportRegression -c Release
```

验证内容包括真实 WPF 调度器、重复导出拦截、失败恢复、快照隔离、CSV 输出和两种 PNG 导出模式。回归程序引用正式的 Main 程序集，无需单独的测试框架依赖。

运行 MVVM 和真实窗口绑定验证：

```powershell
dotnet run --project .\tests\MvvmRegression -c Release
dotnet run --project .\tests\MvvmRegression -c Release -- --group Window
dotnet run --project .\tests\MvvmRegression -c Release -- --smoke samples/0514.txt
dotnet run --project .\tests\MvvmRegression -c Release -- --smoke samples/KQ06005_04.txt
```

回归程序使用真实的 STA 调度器和临时配置，验证命令、方案规则、搜索与编辑、保存与关闭决策、后台导出、DataGrid 待提交输入以及窗口绑定。样例冒烟模式会注入临时配置并创建正式窗口，等待窗口正常关闭；它不能替代手动启动应用或界面目视检查。测试覆盖范围及剩余手动检查项请参见[验证清单](docs/testing/main-mvvm-smoke-checklist.md)。

WPF 项目目标框架为 `net10.0-windows10.0.19041.0`，用于选择 SkiaSharp.Views.WPF 4.152.0 提供的现代 .NET 资源。应用、类库和 WPF 测试项目的目标框架应保持一致；未指定 Windows 平台版本时，会回退到旧版 .NET Framework 资源并产生 NU1701 警告。

## 打开地图

点击“打开”、将 .txt 晶圆地图文件拖入窗口，或通过命令行传入文件路径：

```powershell
dotnet run --project .\src\Main\Main.csproj -c Release -- "H:\maps\KQ06005_04.txt"
```

## 功能

- 使用可配置的 Bin 规则解析晶圆地图文本文件。
- 在设置面板中修改选中芯片的 Bin。
- 按原文本格式保存修改后的地图。
- 支持平移、缩放、适应窗口、旋转、悬停查看、框选、搜索和筛选。
- 修改 Bin 分类、显示名称、颜色、可见性及是否参与统计。
- 导出 PNG 和 CSV。

CSV/PNG 渲染与文件写入在后台执行。导出期间，状态栏显示“正在导出，请稍候…”，编辑、打开文件、重复导出和关闭窗口操作会被阻止，直到导出完成。导出成功或失败后均会恢复正常交互。目前不支持中途取消导出；整图 PNG 的内存需求仍随输出尺寸和缩放比例增加。
