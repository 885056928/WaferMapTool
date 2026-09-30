# WaferMapTool Industrial Gray Design

## Direction

The application uses a dense industrial-control aesthetic: neutral charcoal surfaces, clear structural borders, restrained safety-amber highlights, and data-first typography. Decoration stays minimal; hierarchy comes from surface contrast, spacing, and consistent control states.

## Color Tokens

- Canvas: `#16191B`
- Surface: `#202428`
- Raised surface: `#292E33`
- Hover surface: `#33393E`
- Border: `#444C52`
- Strong border: `#5A646B`
- Primary text: `#E3E6E8`
- Muted text: `#A6ADB3`
- Safety accent: `#D8A23A`
- Accent hover: `#E5B54B`
- Error: `#D24B45`

## Typography

- UI text: `Segoe UI`
- Data, coordinates, Bin values: `Consolas`

## Settings Panel

- The right settings drawer is 540 px wide so rule labels, Bin names, display names, and action groups remain readable without horizontal scrolling.
- Configuration, display switches, and rule actions are grouped into separate vertical sections instead of one dense wrapping row.
- Rule rows use a 34 px height with a flexible name column. Color is represented by a compact swatch button; display, statistics, and confirmation remain compact checkbox columns.
- Long editable values truncate only when necessary and expose the full value through a tooltip.
- The complete drawer and tab-header strip use an opaque surface, preventing map grid or axis text from bleeding through transparent header gaps.

## Geometry

- Corner radius: 2-4 px
- Border thickness: 1 px
- Compact toolbar and panel spacing
- Flat surfaces; no gradients or decorative shadows except standard modal/tooltip elevation

## Interaction States

- Hover: one surface step lighter
- Focus: safety-amber border
- Selected/checked: safety-amber surface or underline
- Disabled: 45% opacity
- Destructive/error: error color

## Application Scope

The shared theme applies to the main workspace, toolbar, status bar, tabs, data grids, side panel, dialogs, inputs, buttons, toggle buttons, checkboxes, radio buttons, combo boxes, list boxes, and scrollbars.

## UI Ownership

`Main` owns all application UI and dialog code. `WaferMap` exposes only `WaferMapControl` plus non-visual interfaces and services, so the map library has no application pages, windows, or settings UI.

The MVVM migration preserves these visual tokens, layout, and control sizing. XAML binds to a root view model and configuration, editing, search, and statistics children. Dialog input validation belongs to dialog view models. View code handles only WPF lifecycle, focus, hit testing, and drawer behavior.

Opening, saving, and exporting share one operation state. Commands reject overlap; the content surface disables during asynchronous work and the status bar describes the active operation. Confirmation keeps the grid available long enough to commit pending edits before a modal prompt. Closing is deferred until the view model accepts it.

Editable rule rows keep stable bound instances while live session rules refresh, so typing does not replace the active editor. New document loads reset the viewport; edits to the current document preserve it. The map presenter is the only view model boundary to the rendering control and releases its event subscriptions when the window closes.

## 模拟挑料

依据 docs/superpowers/specs/2026-09-30-picking-simulation-design.md：当前显示坐标下的蛇形扫描（包含旋转及镜像），多 Bin 勾选，默认 Pass，独立模拟标记。控制页签按方向、目标 Bin、节拍、起点、当前坐标、进度和操作按钮顺序呈现。

规则：运行与暂停期间锁定其他修改操作，控制按钮继续可用；面板不得因自动隐藏而移走运行控制。当前待挑芯片用白色边框，已挑芯片用深色覆盖及交叉线，不能仅依赖颜色区分。

校验：间隔 20～10000 毫秒、无地图或无合格芯片时给出就地文字并禁用开始；暂停保留进度；结束可重开。使用现有按钮焦点、禁用样式与滚动布局，不重设全局窗口几何。

验证：真实 WPF 窗口绑定及忙碌控制测试，覆盖暂停、结束、方案/文件恢复；可通过 WAFERMAP_PICKING_PREVIEW 环境变量保存测试窗口的 PNG 用于视觉检查。

设置面板默认自动隐藏，左侧顶部按钮显示“固定显示”图标及提示；固定后图标切换为“自动隐藏”。该临时界面状态由主 ViewModel 管理，计时、鼠标和收起行为由视图处理，不改变配置持久化格式。固定模式和模拟期间不自动收起，手动收起仍可用。

选区操作：普通单击替换；Ctrl＋单击切换单颗选中；Ctrl＋拖动累积区域（重叠去重）。选区页提供整图反选，包含空位；显示方向和视口不改变反选范围。模拟期间禁止反选，选区高亮、统计与批量编辑索引必须同步。
# 模拟挑料自定义首颗

在地图上单选一颗符合已勾选 Bin 的芯片，点击“设选中芯片为首颗”。本轮仅执行当前显示扫描路径从该芯片开始的后缀，前面的芯片不参与，总数和进度以本轮路径为准。“恢复自动起点”恢复原有扫描起点。旋转、镜像保留同一实际芯片作为起点；重置保留起点，更换地图清除起点。起点被 Bin 条件排除时明确提示并阻止开始，运行和暂停时不可修改起点。
