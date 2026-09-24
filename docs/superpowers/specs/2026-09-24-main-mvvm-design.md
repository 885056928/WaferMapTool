# Main 项目 MVVM 迁移设计

日期：2026-09-24

状态：用户已于 2026-09-24 批准，进入实施计划阶段

工作目录：`.worktrees/wafer-map-tool`，分支：`feature/wafer-map-tool`

## 1. 目标与范围

用户要求将 Main 项目改为 MVVM，已确认采用轻量命令类和属性通知机制，不引入 CommunityToolkit.Mvvm 或其他 MVVM 框架。

完成后，应用流程、输入校验、可执行条件与展示状态由 ViewModel 管理，XAML 通过绑定消费这些状态。窗口不持有业务会话，也不直接调用文件、规则、统计或导出服务。ViewModel 可以在不创建真实窗口、不显示真实对话框的情况下验证。

保留当前界面布局、主题、文字及已有操作语义。保留前两轮尚未提交的配置恢复、解析边界、后台导出和快照隔离修复。生产解决方案仍包含 Main、WaferMap 两个项目。既有 WaferMap 公共接口与文件格式保持兼容。

本次不增加撤销、导出取消、PNG 分块渲染或新文件格式；不把 MVVM 迁移扩展为地图渲染器重写。

## 2. 当前结构与迁移依据

MainWindow 已拆为 Files、Interaction、Configuration、Editing、Export、Statistics 六个 partial 文件，但仍通过具名控件读写状态，按钮依赖事件处理，业务依赖在窗口内部创建。

可复用基础：

- `IWaferMapSession` 已提供属性通知及加载、保存、规则、配置、选区接口；继续作为业务状态的唯一来源。
- `BackgroundExportOperation` 已支持后台执行、重复调用拒绝以及返回调用线程的状态通知。
- `MapExportSnapshot` 已深拷贝文档单元格、规则、显示选项和分类可见性。
- `WaferMapControl` 的 Document、Rules 等为普通 CLR 属性，不能直接用 WPF Binding 作为目标；由 Main 内的适配器处理。
- BinColorDialog 自身承担属性通知与校验，PngExportOptionsDialog 从控件取值；二者都需分离 ViewModel。

## 3. 目标结构

| 位置 | 职责 |
| --- | --- |
| `Main/Infrastructure` | 本地 ObservableObject、RelayCommand、AsyncRelayCommand；只实现本次需要的通知、CanExecute 和异步执行支持 |
| `Main/ViewModels/MainWindowViewModel` | 子 ViewModel 组合、打开/保存/导出、未保存确认、关闭决策、统一操作状态 |
| `Main/ViewModels/ConfigurationViewModel` | 配置方案、Bin 规则行、颜色选择、显示参数、分类过滤及输入校验 |
| `Main/ViewModels/EditingViewModel` | Bin 选择、新符号输入、选区编辑及相关可执行条件 |
| `Main/ViewModels/SearchViewModel` | 搜索文本、结果列表、前后导航、符号高亮和清除命令 |
| `Main/ViewModels/StatisticsViewModel` | 文件摘要、原始/重算/筛选/选区统计、警告和地图状态文本 |
| `Main/ViewModels/BinColorDialogViewModel` | 颜色输入、规范化、调色板选择、校验结果和确认/取消命令 |
| `Main/ViewModels/PngExportOptionsViewModel` | 导出模式、倍率、统计/图例选项、校验和确认/取消命令 |
| `Main/Services` | 对话框接口及 WPF 实现，复用导出快照与后台操作 |
| `Main/Presentation` | 地图适配接口、数据事件和控件适配实现；必要的视图值转换器 |
| `MainWindow.xaml`、`Views/*.xaml` | 布局、绑定、命令与模板 |
| `MainWindow.xaml.cs`、对话框后台代码 | 视图初始化、框架事件转发、关闭窗口和纯视觉交互 |
| `App.xaml.cs` | 显式组合生产依赖、创建窗口、处理启动参数 |

删除迁移后不再承担视图职责的旧 MainWindow partial 文件。不会把全部旧代码机械搬入单个 ViewModel。

## 4. 依赖与数据流

ViewModel 不引用 Window、MessageBox、FileDialog、TextBox、DataGrid、WaferMapControl 或控件名称。允许使用 ICommand 和普通模型类型；不把 Brush、Visibility、RoutedEventArgs 等视图类型作为业务接口参数。

App 负责创建一个 WaferMapSession、一个导出操作对象、对话框服务与地图适配器，并注入根 ViewModel；子 ViewModel 使用同一个会话及统一操作状态。无需依赖注入容器。

`IWaferMapSession` 的通知驱动展示刷新，子 ViewModel 不复制一份可独立修改的文档或规则业务状态。输入草稿、搜索结果和格式化文本属于展示状态，可以由 ViewModel 持有。会话替换 RuleRows 时取消订阅旧行并订阅新行；退出时取消所有订阅，避免重复触发。

子 ViewModel 以明确事件报告“规则已应用”“文档已编辑”等变化，根 ViewModel 协调地图更新、统计刷新及命令刷新，不通过全局消息总线通信。

## 5. 命令与统一状态

RelayCommand 支持无参及携带业务参数的操作，显式触发 CanExecuteChanged。AsyncRelayCommand 暴露可等待的 ExecuteAsync，阻止自身重入，执行期间刷新 CanExecute，并在 finally 恢复状态。ICommand 的异步入口观察异常并交给注入的错误处理，不丢弃 Task。

根 ViewModel 维护统一操作状态：空闲、确认流程、加载、保存、导出。互斥约束不能仅依赖按钮禁用；直接调用命令或文件加载入口同样需要检查。确认流程内允许由协调器调用私有保存步骤，不通过再次抢占操作状态的公共命令调用保存。

关键可执行条件：

- 打开、配置变更和关闭决策：没有其他操作或确认流程在进行。
- 保存：空闲且 Session.CanSave。
- 导出、搜索、适应窗口、旋转：空闲且已加载文档。
- 搜索导航：空闲且存在搜索结果。
- Bin 编辑：空闲、有选区，输入符号有效。

根 ViewModel 提供 IsInteractionEnabled、HasDocument、OperationStatusText 等绑定属性。所有状态恢复均在 finally 执行，异常弹窗在界面线程呈现。保持导出期间禁止编辑、重复导出、打开和关闭的现有行为。

## 6. 对话框服务

`IUserDialogService` 用普通参数和结果表达：选择地图/配置输入路径、选择输出路径、未保存修改的保存/放弃/取消决定、删除与重置确认、错误/成功通知、颜色选择、PNG 参数选择。

WPF 实现封装 Microsoft.Win32 对话框、MessageBox 和现有窗口，并设置正确的 Owner。服务只收集输入和显示信息；是否保存、是否继续、何时导出由 ViewModel 决定。取消返回空结果，不当作错误。

颜色和 PNG 参数窗口绑定各自 ViewModel。确认成功发出携带结果的关闭请求，窗口负责设置 DialogResult；校验失败保持打开并通过服务显示原有警告。颜色预览通过视图转换器由字符串生成 Brush，ViewModel 不创建 WPF 画刷。

## 7. 地图适配与视图事件

`IWaferMapPresenter` 对 ViewModel 暴露下列有限能力：

- 加载新文档并重置视图；替换编辑后的文档并保留视口。
- 应用规则、显示选项、分类可见性和当前配置名称。
- 更新选区、搜索结果与高亮符号。
- 适应窗口、旋转、定位单元格。
- 在界面线程返回导出需要的视口数值快照：旋转、翻转、缩放、中心和逻辑宽高。
- 用普通数据事件报告悬停、选区和视口变化。

WPF 实现接触 WaferMapControl，负责属性写入和 RequestRender；接口不暴露控件本身或活的 ViewportState。显示尺寸在捕获时读取，后台导出不访问适配器。适配器管理控件事件订阅并可释放。

MainWindow 保留拖放格式识别和路径转发、带文本框焦点判断的快捷键转发、图例鼠标命中转发、抽屉计时和鼠标进入/离开等视图行为。转发只携带路径、符号或索引，业务判断进入命令。F、R、Ctrl+R、Ctrl+O、Escape 沿用当前行为，文本输入期间不误触发地图快捷键。

DataGrid 通过绑定直接编辑规则行。保存、导出和切换配置前，视图层的编辑提交桥接负责提交当前单元格/行，并将成功与否返回命令流程；桥接接口不暴露 DataGrid。提交失败不继续使用过期值。ViewModel 负责 ApplyRuleChanges，并维持原有规则变更、统计和 IsDirty 语义。

## 8. 关键流程行为

### 打开与保存

菜单、拖放、命令行和 MainWindow.LoadFileAsync 兼容入口均委托同一个根 ViewModel 流程。打开新文件前处理未保存确认；保存失败或取消保存路径时停止后续打开。加载失败保留旧文档。加载成功清空旧搜索与选区并按原逻辑应用配置。

保存仍调用 Session.SaveModifiedAsync；保留当前建议文件名、原格式写出、原子替换与脏状态处理。Classic 保存成功后切换为重算头部统计；后续编辑和规则语义变更仍按原行为刷新。

### 关闭

窗口 Closing 只负责取消当前关闭、等待 ViewModel.RequestCloseAsync 的决定，获准后通过 Dispatcher 延迟再次 Close。视图保留防止第二次关闭重新询问的标记，ViewModel 防止确认流程重入。忙碌直接拒绝关闭；无修改允许关闭；取消或保存失败保持窗口打开。

### 异步导出

提交待编辑规则，收集路径与选项，再在界面线程创建 MapExportSnapshot。BackgroundExportOperation 继续承担后台计算和写文件。根 ViewModel 显示忙碌状态并处理结果；后台任务不能读取 Session 的可变规则或任何视图对象。用户取消任意对话框时不启动任务。

### 配置、编辑和统计

保留配置的创建、重命名、删除、切换、导入导出、保存和重置。显示选项的当前区域性/InvariantCulture 数值解析、非有限值拒绝以及 CellGap 范围沿用现状。

编辑成功后保留地图视口；刷新规则、选区统计、摘要和可保存状态。统计 ViewModel 只呈现业务计算结果，不重新定义良率或分类口径。

## 9. 测试与验收

保留并运行现有 22 项 BoundaryRegression 和 5 项 ExportRegression。新增 MVVM 回归 runner，直接引用生产 Main 程序集；通过内部可见性授权测试访问必要类型，避免复制 ViewModel 源文件后测试另一个版本。不增加测试框架 NuGet 依赖。

业务测试使用真实 WaferMapSession 和临时配置/地图路径；对话框与地图适配器使用替身，只替代无法无人值守操作的视图边界。断言实际状态、文件内容和决策，不以“替身被创建”作为验收。

覆盖：

1. 无文档、加载成功、加载失败、选区改变及规则改变后的属性通知和 CanExecute。
2. 未保存确认的保存/放弃/取消、取消保存路径、写入失败、关闭重入和忙碌拒绝关闭。
3. 配置切换与删除最后一个配置失败、规则行订阅替换、颜色与倍率校验。
4. 文本输入和提交规则后保存/导出使用最新值；分类过滤、搜索导航与编辑保留视口。
5. 异步导出成功、失败恢复、重复拒绝和快照隔离。
6. WPF Dispatcher 集成：实例化使用临时会话的 MainWindow，检查关键绑定、命令禁用及关闭转发；测试不得读写真实 AppData 配置。
7. Release 构建、两份样本启动/加载/关闭检查，以及人工可复现的快捷键、拖放、对话框和抽屉检查清单。

验收门槛：MainWindow 不持有 Session、不计算统计、不执行业务文件 I/O；业务按钮由命令绑定驱动；ViewModel 不读取具名控件；子 ViewModel 与服务边界可独立测试；现有回归全通过。既有 NU1701 警告单独报告，不隐去或借迁移无关升级依赖。

## 10. 迁移约束与审阅

实施时以当前未提交工作区为基线，不回退到 HEAD 覆盖前两轮修复。本文单独提交，其他源代码不随设计提交。实现迁移分阶段保持可构建，最终移除已迁出的窗口业务代码，更新 README 与 DESIGN.md 的职责说明。

自检：已明确地图普通属性适配、对话框所有权、规则编辑提交、确认中的嵌套保存、关闭重入、UI 线程快照、事件释放及测试隔离。未引入新框架依赖，未改变渲染、导出取消与格式支持范围。

下一步：审阅 `docs/superpowers/plans/2026-09-24-main-mvvm.md`，并由用户选择执行方式。
