# 统一可配置文本晶圆地图解析实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking. 用户已选择在当前任务中顺序实施，不分派并行实现。

**Goal:** 用统一、可配置的文本矩阵解析流程替换客户专用解析器，支持现有 18 个样例、可视化设置与 JSON 方案管理。

**Architecture:** 扩展现有 WaferMapProfile，客户差异用预置或自定义配置表达。TextWaferMapParser 统一完成定位、分词和校验，Session 合成文档与规则后一次发布；试解析复用该流程但不发布。结果统一为现有 RowData 文档，继续使用现有写出、显示与模拟功能。

**Tech Stack:** C#、.NET 10、WPF、现有 MVVM 命令和 System.Text.Json；不新增依赖。

**Spec:** `docs/superpowers/specs/2026-10-04-unified-text-wafermap-parsing-design.md`

## Global Constraints

- 仅二维文本矩阵和常见单行 CSV；不增加坐标列表、二进制、Excel、XML、OCR、脚本或新的 .wmap 文件格式。
- 保留 4,000,000 单元格、65,536 符号、64 Mi UTF-16 字符上限，尺寸检查在矩阵分配前执行。
- 不一致行宽不补齐、不裁剪；未知符号、空字段和缺结束标记必须有明确结果。
- 不从文件名、字符大小或 Total Pass 数量猜测每个符号的业务含义。
- 保存文件中的 WaferMapToolRules 优先；客户明确规则其次，来源声明再次，未知符号待确认。
- 修改保持原编码及换行，添加必要中文注释；ViewModel 使用属性、命令、方法 region，界面沿用工业灰主题和 MVVM。
- 保留当前未提交修改的业务意图及有效测试；不修改样例原件、不上传客户文件，不提交或推送 Git。
- 同一工作树顺序编辑及验证，复用当前 worktree；不修改搜索、模拟、绘制算法等无关代码。

## Review Focus

1. 矩阵首字符恰好为冒号、数字或头字段片段：进入数据区后不能被头字段识别吞掉；任务 2 测试。
2. 非前缀裸矩阵出现两个等宽区段或多种分词解释：不得自动合并或按预置顺序猜测；任务 3 测试。
3. CSV 连续/末尾空字段及转义引号：保留字段位置，仅显式空值映射可转为 NoDie；任务 2 测试。
4. 旧 JSON、非法新配置或保存失败：保留原 Bin/显示设置及活动方案，不能部分写入；任务 1、4 测试。
5. 试解析中更改配置、取消或关闭窗口：旧结果不能覆盖主地图或被标成当前有效；任务 5 测试。

---

## 文件与接口约定

以下路径相对于 `H:/程序集/晶圆地图工具/.worktrees/wafer-map-tool`。

| 文件 | 职责 |
| --- | --- |
| 新增 `src/WaferMap/Configuration/TextImportOptions.cs` | 导入选项、枚举、字段映射、深拷贝及校验 |
| 修改 `src/WaferMap/Configuration/WaferMapProfile.cs`、`WaferMapSettingsStore.cs` | 方案携带选项，旧 JSON 默认迁移，外部配置校验 |
| 修改 `src/WaferMap/Parsing/TextWaferMapParser.cs` | 唯一矩阵解析流水线 |
| 新增 `src/WaferMap/Parsing/TextImportPresets.cs` | 结构匹配条件与导入选项数据；不含客户解析执行类 |
| 新增 `src/WaferMap/Models/TextImportResult.cs` | 文档、源行范围、诊断、来源初始规则 |
| 删除三个旧专用解析器 | 仅在所有调用迁移及有效边界测试通过后删除 |
| 修改 `src/WaferMap/Abstractions/IWaferMapSession.cs`、`ViewModels/WaferMapSession.cs` | 配置快照、规则优先级、正式加载与无副作用试解析 |
| 新增 `src/Main/ViewModels/TextImportViewModel.cs` | 解析选项草稿、校验、试解析和取消 |
| 修改 `src/Main/ViewModels/ConfigurationViewModel.cs`、`MainWindowViewModel.cs` | 组合解析面板、规则新增删除、方案同步 |
| 修改 `src/Main/MainWindow.xaml`、`Services/WpfUserDialogService.cs` | 文本解析页、Bin 操作、良率排除及文本文件筛选 |
| 修改既有回归测试；新增 `tests/MvvmRegression/TextImportTests.cs` | Session/配置界面/持久化行为 |
| 新增 `tests/MvvmRegression/SampleImportTests.cs` | 本地样例精确验收及窗口显示 |
| 修改 `README.md` | 中文配置、规范化保存及限制说明 |

### 任务 1：可持久化的导入选项

**Interfaces:** `WaferMapProfile.TextImport: TextImportOptions`；`TextImportOptions.Clone(): TextImportOptions`、`Validate(): void`。枚举 `TextImportMode { Auto, Custom }`、`TextCellFormat { Characters, Whitespace, Delimited }`、`TextDimensionPolicy { ActualMatrix, StrictHeader }`。选项包含 Mode（默认 Auto）、PresetId（可空）、CellFormat、Delimiter、RowPrefixes、StartMarker、EndMarker、DimensionPolicy（默认 ActualMatrix）、EmptyFieldSymbol（可空）、HeaderMappings。`TextHeaderMapping` 携带字段目标枚举、字面别名、键值分隔符和可选头前缀；允许多个映射，支持同行多个字段。允许符号复用 BinRules，不复制第二份符号表。

**Files:** 上表配置文件；`tests/BoundaryRegression/Program.cs`；`tests/MvvmRegression/PersistenceTests.cs`。

- [x] 添加 `OldProfileDefaultsPreserveRules`、`ImportOptionsRoundTrip`、`InvalidImportOptionsDoNotReplaceProfile`：旧 JSON 默认 Auto/ActualMatrix，原颜色及显示不变；全部选项往返一致；非法枚举、空分隔符、冲突前缀/标记被拒绝。
- [x] 执行 `dotnet run --project tests/BoundaryRegression -c Release`，确认新增断言因缺少选项支持失败。
- [x] 实现 DTO、深拷贝及存储校验；复用原配置损坏备份和写入流程，不改变旧配置键。
- [x] 同步 Session 的方案创建、导出、保存和回滚快照，验证 `ProfileSaveFailureRestoresImportOptions` 不丢失原活动方案。
- [x] 执行 BoundaryRegression 及 `dotnet run --project tests/MvvmRegression -c Release -- --group Persistence`，确认新增及既有断言通过。

### 任务 2：统一的显式配置矩阵解析

**Interfaces:** 新增 `TextWaferMapParser.Parse(string text, TextImportOptions options, IReadOnlyList<BinRule> configuredRules, CancellationToken cancellationToken = default): TextImportResult`；保留 `Parse(string text): WaferMapDocument` 作为自动默认入口，返回新流程的 Document。`TextImportResult` 属性为 Document、FirstDataLine、LastDataLine（1 起算）、Diagnostics（字符串只读列表）、SourceRules（BinRule 只读列表）。输出 Document.Format 恒为 RowData。

**Files:** `TextWaferMapParser.cs`、`TextImportResult.cs`、BoundaryRegression。

- [x] 添加显式配置测试 `CustomPrefixAndAlphabet`（DataRow:、.1$X）、`FullSymbolsStayWhole`（001/___/$$$/F2）、`CsvQuotedAndEmptyFields`（转义引号、连续空值、尾空值）、`ColonFirstCellIsNotHeader`。
- [x] 添加 `UnknownSymbolReportsSourceLine`、`RaggedRowsAreRejected`、`MissingEndMarkerIsRejected`、`BlankRowInsideRegionIsRejected`；断言错误行号及失败，不允许丢行或默认补齐。空字段未配置时报错，配置 EmptyFieldSymbol 后保留位置且要求该符号为 NoDie。
- [x] 执行 BoundaryRegression，记录新增测试失败，避免同时调用旧专用实现让测试假通过。
- [x] 实现逐行状态流程、前缀仅剥离一次、字符或完整字段分词、单行 CSV 引号状态处理及源行诊断。Custom 模式用完整配置规则限定符号；不以颜色/可见性筛选数据。
- [x] 实现 ActualMatrix/StrictHeader，声明尺寸及计数保留到 AdditionalHeaders，差异进入 Diagnostics；尺寸与符号上限在分配/编码前校验，循环检查取消。
- [x] 迁移现有资源限制和合法头校验断言；执行 BoundaryRegression，确认全部通过。

### 任务 3：预置数据与自动匹配，替换旧解析器

**Interfaces:** `TextImportPresets.Match(string text): IReadOnlyList<TextImportOptions>`，`Get(string id): TextImportOptions` 返回独立快照；稳定 ID 为 classic、rowdata、prefixed-characters、wafer-map、crrc、kpr、mapping。相同候选结果可合并，不同矩阵/分词输出抛 WaferMapParseException 并列出候选 ID，用户可设置 PresetId 选择。

**Files:** `TextImportPresets.cs`、`TextWaferMapParser.cs`；删除 RowDataWaferMapParser.cs、BracedWaferMapParser.cs、KprWaferMapParser.cs；调整 BoundaryRegression、PersistenceTests。

- [x] 添加 `AutomaticDetectionIgnoresFilename`、`AmbiguousMatricesRequireConfiguration`、`NumericHeaderIsNotMatrix` 和旧 Classic 描述字段、KPR 首行冒号的回归断言。
- [x] 执行 BoundaryRegression，确认未实现自动匹配及歧义时新增断言失败。
- [x] 将结构标记、别名、分隔方式和初始规则写入预置数据：RowData 多字符与紧凑前缀区别、WAFER_MAP 的 MAP 区间、CRRC Empty/CRC、KPR 与 mapping 头前缀；支持 Lot NO/Lot ID、// 头字段、同行 Column/Row。
- [x] 自动模式允许发现未知符号并设置 IsConfirmed=false；只有来源声明或可解释的预置语义可初始化分类。客户自定义符号表仍严格校验。明确区间外的结构尾标记按预置处理，不能吞掉区间内异常行。
- [x] 替换旧 ParseClassic 分支及所有专用解析器调用，确认 `rg 'RowDataWaferMapParser|BracedWaferMapParser|KprWaferMapParser|ParseClassic' src tests` 无剩余代码引用，再删除旧文件。
- [x] 执行 BoundaryRegression 和 Persistence 组，保留原实质断言；仅按统一 RowData 格式调整被授权改变的格式期望。

### 任务 4：正式加载、规则优先级与规范化保存

**Interfaces:** 在 IWaferMapSession 添加 `ActiveTextImportOptions: TextImportOptions`（返回快照）、`UpdateActiveTextImportOptions(TextImportOptions options): void`、`PreviewFileAsync(string path, TextImportOptions options, IReadOnlyList<BinRule> configuredRules, CancellationToken cancellationToken = default): Task<TextImportResult>`、`AddBinRule(string symbol): void`、`RemoveBinRule(string symbol): void`。保留原 `LoadFileAsync(string path)` 签名，使用活动配置及规则快照调用相同解析准备流程。

**Files:** Session、IWaferMapSession、受影响测试替身、PersistenceTests、TextImportTests；仅必要时修改现有 WaferMapWriter。

- [x] 添加 `SavedRulesOverrideCustomerRules`、`CustomerRulesOverrideSourceDefaults`、`SourceCountsWarnWithoutChangingCells`、`FailedLoadPreservesDirtyMap`、`PreviewDoesNotPublishDocument`。
- [x] 执行 `dotnet run --project tests/MvvmRegression -c Release -- --group Import`，确认新增断言失败。
- [x] 将文件读取、配置快照、统一解析及规则合成复用为一次准备流程；WaferMapToolRules 完整校验成功后优先合并，全部完成后正式加载一次发布。试解析不更新路径、规则、选区或脏状态。
- [x] 实现选项草稿更新及规则新增删除，不能删除当前文档仍使用的符号；允许未加载时新增合法符号。更新配置不自动重解析当前文档，方案切换沿用既有提示和回滚机制。
- [x] 添加 `NormalizedSaveReloadPreservesCellsRulesAndSource`，用独立设置路径保存后重开，断言完整符号矩阵、排除良率及源尺寸/计数保留。
- [x] 执行 Import、Persistence 两组，确认全部通过；保持搜索及模拟原加载重置行为。

### 任务 5：可视化设置、规则编辑和安全试解析

**Interfaces:** ConfigurationViewModel 增加 `TextImport: TextImportViewModel`、`NewBinSymbol: string`、`AddBinCommand: RelayCommand`、`RemoveBinCommand: RelayCommand<BinRuleViewModel>`。TextImportViewModel 使用 `Draft: TextImportOptions`、`ValidationMessage: string`、`PreviewSummary: string`、`IsPreviewStale: bool`、`PreviewCommand: AsyncRelayCommand`、`CancelPreviewCommand: RelayCommand`，提供 `CommitOptions(): bool` 和 `RefreshFromProfile(): void`。草稿字段通过包装属性/绑定通知修改，不能依赖 DTO 自动通知。

**Files:** 上表 Main 文件、TextImportTests、受影响界面行为测试；实施前读取两项 frontend-design 技能及现有 DESIGN.md。

- [x] 添加 `AddBinBeforeLoading`、`ImportDraftSurvivesRuleRefresh`、`PreviewFailurePreservesMainMap`、`CancelledOrOutdatedPreviewCannotPublish`，验证切换方案和编辑提交不遗漏解析配置。
- [x] 执行 Import 组，确认新增行为测试失败。
- [x] 实现 VM 草稿校验/提交及试解析；使用既有 OperationState.Loading 租约，取消令牌由 VM 持有并释放。配置变化增加版本，结果返回后校验版本及取消状态；保留旧结果时标记过期。
- [x] 新增“文本解析”页：模式/预置、格式、分隔符、前缀列表、起止标记、尺寸依据、空字段映射、元数据映射；错误靠近输入显示。试解析显示源行范围、尺寸、Bin 数量及诊断，失败保留主地图。
- [x] 规则表增加新增/删除及 ExcludeFromYield 列；方案保存/切换、JSON 导入导出先提交合法草稿，失败不改变方案。文件选择滤镜包含 TXT、CSV、CP1 及所有文件。
- [x] 执行 Import 组及既有配置/窗口行为组；实际窗口检查页签、长前缀/诊断、按钮禁用和关闭取消，保持固定显示/自动隐藏行为。

### 任务 6：全部样例及交付验证

**Files:** SampleImportTests、README.md；只读取 samples。

- [x] 建立独立样例期望表并测试完整符号计数、宽高、源元数据，不由新解析器生成期望。18 文件逐个测试：0514 292×292；map.TXT/map1.cp1 100×100；KQ06005_04 63×123；678 325×225；678 - 矩形 325×118；678 - 不规则矩形 99×22；MAP File 35×42；20251014095832/20251014095842 259×259；optimized 880×467；4 个 KPR 63×123；mapping 150×145；wafer_data/中车map 38×37。相同内容的副本仍分别验证加载。
- [x] 对每文件独立逐行统计原始矩阵，核对与预先记录的期望及新结果一致；对 678 等声明差异和 KQ/KPR 计数差异检查诊断，对未知分类检查待确认。
- [x] 执行 `dotnet run --project tests/MvvmRegression -c Release -- --group Samples`；样例缺失明确报告，不能把未执行计为通过。大文件案例按实际耗时调整该案例超时，不降低断言。
- [x] 用既有 `--smoke <绝对样例路径>` 逐文件加载实际窗口，并渲染核对各格式；失败定位任务内原因，测试图片仅写临时目录。
- [x] 更新中文 README：客户配置示例 . / 1 / $ / X、DataRow:、多字符与 CSV、JSON 管理、试解析、实际尺寸/严格尺寸、规则优先级、规范化保存及文本范围限制。
- [x] 顺序执行 BoundaryRegression、MvvmRegression 全组、ExportRegression，然后 `dotnet build WaferMapTool.sln -c Release --no-restore`；要求零失败、零编译错误，报告实际警告情况。
- [x] 执行 `git diff --check` 并审查改动，确认样例内容未变化、无遗留专用入口及无关算法修改；记录实际结果，不提交或推送。

## 自审及执行交接

已核对设计各项归属：配置/旧 JSON→任务 1；行筛选/分词/限制→任务 2；预置/歧义/移除旧实现→任务 3；规则/原子加载/保存→任务 4；MVVM/JSON 操作/试解析→任务 5；18 样例/显示/中文说明/回归→任务 6。五项 Review Focus 均落实到具体测试，接口名称和任务引用一致。

用户审阅本计划后，在当前任务顺序实施。该实施不包含 Git 提交、推送或客户样例上传。
