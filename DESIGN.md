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
