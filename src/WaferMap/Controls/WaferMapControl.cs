using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;
using WaferMap.Configuration;
using WaferMap.Interaction;
using WaferMap.Models;
using WaferMap.Rendering;
using WaferMap.Rules;

namespace WaferMap.Controls;

public sealed class WaferMapControl : SKElement
{
    private static readonly SKColor DefaultBackgroundColor = new(0x11, 0x16, 0x1C);

    private readonly WaferMapRenderer _renderer = new();
    private WaferMapDocument? _document;
    private BinRuleSet _rules = BinRuleSet.CreateDefault();
    private BinCategoryVisibility _categoryVisibility = new();
    private IReadOnlySet<int> _selectedIndices = new HashSet<int>();
    private IReadOnlySet<int> _searchMatches = new HashSet<int>();
    private string? _highlightedSymbol;
    private string _activeProfileName = string.Empty;
    private int _logicalViewportWidth;
    private int _logicalViewportHeight;
    private bool _needsInitialFit;
    private bool _isPanning;
    private MouseButton _panButton;
    private Point _lastPanPoint;
    private Point _panStartPoint;
    private bool _panMoved;
    private bool _isSelecting;
    private Point _selectionStart;
    private Point _selectionEnd;
    private int? _lastHoveredIndex;
    private bool _renderPending;
    private readonly Dictionary<int, int> _pickingOrder = new();
    private int _pickedCount;
    private int? _pickingCurrent;
    private IReadOnlyList<int> _movementPath = Array.Empty<int>();
    private readonly Dictionary<int, int> _movementOrder = new();
    private int _movementStep;
    private int? _movementA, _movementB;

    /// <summary>记录本轮移动路径和端点；回放只改变步数，不复制路径或修改 Bin。</summary>
    public void SetMovementPath(IReadOnlyList<int> path, int? startIndex, int? endIndex)
    {
        VerifyAccess(); ArgumentNullException.ThrowIfNull(path);
        if (path.Any(index => Document is null || (uint)index >= (uint)Document.CellCount)
            || (startIndex is { } a && (Document is null || (uint)a >= (uint)Document.CellCount))
            || (endIndex is { } b && (Document is null || (uint)b >= (uint)Document.CellCount)))
            throw new ArgumentOutOfRangeException(nameof(path));
        _movementPath = path.ToArray(); _movementOrder.Clear();
        for (var order = 0; order < path.Count; order++) _movementOrder.Add(path[order], order);
        _movementStep = 0; _movementA = startIndex; _movementB = endIndex;
        ClearPicking(); RequestRender();
    }
    public void UpdateMovementStep(int completedSteps)
    {
        VerifyAccess();
        if (completedSteps < 0 || completedSteps > Math.Max(0, _movementPath.Count - 1)) throw new ArgumentOutOfRangeException(nameof(completedSteps));
        _movementStep = completedSteps; RequestRender();
    }
    public void ClearMovement()
    {
        VerifyAccess(); _movementPath = Array.Empty<int>(); _movementOrder.Clear();
        _movementStep = 0; _movementA = null; _movementB = null; RequestRender();
    }

    /// <summary>一次记录索引顺序，节拍更新仅改变计数，避免复制所有已挑位置。</summary>
    public void BeginPicking(IReadOnlyList<int> path)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(path);
        ClearMovement();
        _pickingOrder.Clear();
        for (var order = 0; order < path.Count; order++) _pickingOrder.Add(path[order], order);
        _pickedCount = 0; _pickingCurrent = null; RequestRender();
    }
    public void UpdatePicking(int pickedCount, int? currentIndex)
    {
        VerifyAccess();
        if (pickedCount < 0 || pickedCount > _pickingOrder.Count) throw new ArgumentOutOfRangeException(nameof(pickedCount));
        _pickedCount = pickedCount; _pickingCurrent = currentIndex; RequestRender();
    }
    public void ClearPicking()
    {
        VerifyAccess(); _pickingOrder.Clear(); _pickedCount = 0; _pickingCurrent = null; RequestRender();
    }
    private readonly TextBlock _cellToolTipText = new()
    {
        FontFamily = new FontFamily("Microsoft YaHei UI"),
        FontSize = 12,
        Foreground = Brushes.White,
        TextWrapping = TextWrapping.NoWrap
    };
    private readonly ToolTip _cellToolTip = new()
    {
        Placement = PlacementMode.Relative,
        PlacementTarget = null,
        HorizontalOffset = 16,
        VerticalOffset = 18,
        StaysOpen = true,
        HasDropShadow = true,
        Padding = new Thickness(9, 7, 9, 7),
        Background = new SolidColorBrush(Color.FromRgb(0x18, 0x21, 0x2B)),
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x48, 0x68, 0x7A)),
        Foreground = Brushes.White
    };

    public WaferMapControl()
    {
        Focusable = true;
        ClipToBounds = true;
        _cellToolTip.PlacementTarget = this;
        _cellToolTip.Content = _cellToolTipText;

        MouseWheel += OnMouseWheel;
        MouseMove += OnMouseMove;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseDown += OnMouseDown;
        MouseUp += OnMouseUp;
        SizeChanged += OnSizeChanged;
        MouseLeave += OnMouseLeave;
        Unloaded += OnUnloaded;
    }

    public WaferMapDocument? Document
    {
        get => _document;
        set
        {
            if (ReferenceEquals(_document, value))
            {
                return;
            }

            _document = value;
            _needsInitialFit = value is not null;
            _lastHoveredIndex = null;
            CancelInteraction();
            TryInitialFit();
            RequestRender();
        }
    }

    public void ReplaceDocumentPreservingViewport(WaferMapDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (ReferenceEquals(_document, document))
        {
            RequestRender();
            return;
        }

        _document = document;
        _needsInitialFit = false;
        _lastHoveredIndex = null;
        CancelInteraction();
        RequestRender();
    }

    public BinRuleSet Rules
    {
        get => _rules;
        set
        {
            _rules = value ?? throw new ArgumentNullException(nameof(value));
            _renderer.InvalidateCache();
            RequestRender();
        }
    }

    public WaferMapRenderOptions RenderOptions { get; } = new();

    public BinCategoryVisibility CategoryVisibility
    {
        get => _categoryVisibility;
        set
        {
            _categoryVisibility = value ?? throw new ArgumentNullException(nameof(value));
            RenderOptions.CategoryVisibility = value;
            _renderer.InvalidateCache();
            RequestRender();
        }
    }

    public ViewportState Viewport { get; } = new()
    {
        LeftInset = WaferMapLayout.LeftAxisWidth,
        TopInset = WaferMapLayout.TopAxisHeight
    };

    public string ActiveProfileName
    {
        get => _activeProfileName;
        set => _activeProfileName = value ?? string.Empty;
    }

    public IReadOnlySet<int> SelectedIndices
    {
        get => _selectedIndices;
        set
        {
            _selectedIndices = value ?? throw new ArgumentNullException(nameof(value));
            RequestRender();
        }
    }

    public IReadOnlySet<int> SearchMatches
    {
        get => _searchMatches;
        set
        {
            _searchMatches = value ?? throw new ArgumentNullException(nameof(value));
            RequestRender();
        }
    }

    public string? HighlightedSymbol
    {
        get => _highlightedSymbol;
        set
        {
            if (string.Equals(_highlightedSymbol, value, StringComparison.Ordinal))
            {
                return;
            }

            _highlightedSymbol = value;
            RequestRender();
        }
    }

    public bool IsRenderPending => _renderPending;
    public string RotationText => $"{(int)Viewport.Rotation}°";

    public event EventHandler<CellHoveredEventArgs>? CellHovered;
    public event EventHandler<SelectionChangedEventArgs>? SelectionChanged;
    public event EventHandler? ViewportChanged;

    public void ApplyDisplayOptions(DisplayOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        RenderOptions.ApplyDisplayOptions(options);
        RenderOptions.CategoryVisibility = CategoryVisibility;
        Viewport.InvertX = options.InvertX;
        Viewport.InvertY = options.InvertY;
        _renderer.InvalidateCache();
        RequestRender();
    }

    public void RequestRender()
    {
        if (_renderPending)
        {
            return;
        }

        _renderPending = true;
        CompositionTarget.Rendering += OnCompositionTargetRendering;
    }

    public void FitToView()
    {
        if (!TryInitialFit(force: true))
        {
            _needsInitialFit = Document is not null;
        }
    }

    public void ZoomBy(double factor)
    {
        if (factor <= 0 || double.IsNaN(factor) || double.IsInfinity(factor))
        {
            return;
        }

        if (_logicalViewportWidth <= 0 || _logicalViewportHeight <= 0)
        {
            return;
        }

        Viewport.ZoomAt(
            _logicalViewportWidth / 2d,
            _logicalViewportHeight / 2d,
            _logicalViewportWidth,
            _logicalViewportHeight,
            factor);
        RaiseViewportChanged();
        RequestRender();
    }

    public void RotateClockwise()
    {
        var oldDisplaySize = Document is null
            ? new CellCoordinate(0, 0)
            : RotationMath.GetDisplaySize(
                Document.Width,
                Document.Height,
                Viewport.Rotation,
                Viewport.InvertX,
                Viewport.InvertY);

        Viewport.Rotation = Viewport.Rotation switch
        {
            RotationAngle.Degrees0 => RotationAngle.Degrees90,
            RotationAngle.Degrees90 => RotationAngle.Degrees180,
            RotationAngle.Degrees180 => RotationAngle.Degrees270,
            _ => RotationAngle.Degrees0
        };

        if (Document is not null)
        {
            var newDisplaySize = RotationMath.GetDisplaySize(
                Document.Width,
                Document.Height,
                Viewport.Rotation,
                Viewport.InvertX,
                Viewport.InvertY);
            if (oldDisplaySize != newDisplaySize)
            {
                _needsInitialFit = true;
                TryInitialFit(notify: false, force: true);
            }
        }

        RaiseViewportChanged();
        RequestRender();
    }

    public void CenterOnCell(int cellIndex, double minimumZoom = 12)
    {
        if (Document is null || (uint)cellIndex >= (uint)Document.CellCount)
        {
            return;
        }

        var x = cellIndex % Document.Width;
        var y = cellIndex / Document.Width;
        var display = RotationMath.ToDisplay(
            x,
            y,
            Document.Width,
            Document.Height,
            Viewport.Rotation,
            Viewport.InvertX,
            Viewport.InvertY);

        Viewport.CenterX = display.X + 0.5;
        Viewport.CenterY = display.Y + 0.5;
        if (!double.IsNaN(minimumZoom) && !double.IsInfinity(minimumZoom) && minimumZoom > 0)
        {
            Viewport.Zoom = Math.Max(Viewport.Zoom, Math.Min(minimumZoom, 32));
        }

        _needsInitialFit = false;
        RaiseViewportChanged();
        RequestRender();
    }

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        base.OnPaintSurface(e);

        var canvas = e.Surface.Canvas;
        var dpi = VisualTreeHelper.GetDpi(this);
        canvas.Save();
        try
        {
            if (!IgnorePixelScaling)
            {
                canvas.Scale(
                    Math.Max(0.01f, (float)dpi.DpiScaleX),
                    Math.Max(0.01f, (float)dpi.DpiScaleY));
            }

            if (Document is null)
            {
                canvas.Clear(WaferMapRenderer.ParseColor(RenderOptions.BackgroundColor, DefaultBackgroundColor));
                return;
            }

            var viewportWidth = _logicalViewportWidth > 0
                ? _logicalViewportWidth
                : Math.Max(1, (int)Math.Round(ActualWidth));
            var viewportHeight = _logicalViewportHeight > 0
                ? _logicalViewportHeight
                : Math.Max(1, (int)Math.Round(ActualHeight));

            _renderer.Draw(
                canvas,
                Document,
                Rules,
                Viewport,
                RenderOptions,
                SelectedIndices,
                SearchMatches,
                _lastHoveredIndex ?? -1,
                viewportWidth,
                viewportHeight,
                HighlightedSymbol,
                CategoryVisibility,
                _pickingOrder,
                _pickedCount,
                _pickingCurrent,
                _movementPath,
                _movementOrder,
                _movementStep,
                _movementA,
                _movementB);

            if (_isSelecting)
            {
                DrawSelectionRectangle(canvas);
            }
        }
        finally
        {
            canvas.Restore();
        }
    }

    private void OnCompositionTargetRendering(object? sender, EventArgs e)
    {
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
        _renderPending = false;
        InvalidateVisual();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
        _renderPending = false;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _logicalViewportWidth = Math.Max(0, (int)Math.Round(ActualWidth));
        _logicalViewportHeight = Math.Max(0, (int)Math.Round(ActualHeight));
        TryInitialFit();
        RequestRender();
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_logicalViewportWidth <= 0 || _logicalViewportHeight <= 0)
        {
            return;
        }

        var position = e.GetPosition(this);
        var factor = Math.Pow(1.15, e.Delta / 120d);
        Viewport.ZoomAt(position.X, position.Y, _logicalViewportWidth, _logicalViewportHeight, factor);
        RaiseViewportChanged();
        RequestRender();
        e.Handled = true;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Focus();
        HideCellToolTip();
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        EndInteraction(MouseButton.Left);
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        Focus();
        HideCellToolTip();

        if (_logicalViewportWidth <= 0 || _logicalViewportHeight <= 0 || Document is null)
        {
            return;
        }

        var controlPressed = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        var action = WaferMapPointerGesture.GetStartAction(e.ChangedButton, e.ClickCount, controlPressed);

        switch (action)
        {
            case WaferMapPointerAction.FitToView:
                FitToView();
                e.Handled = true;
                return;
            case WaferMapPointerAction.BoxSelect:
                _isSelecting = true;
                _selectionStart = e.GetPosition(this);
                _selectionEnd = _selectionStart;
                CaptureMouse();
                Cursor = Cursors.Cross;
                RequestRender();
                e.Handled = true;
                return;
            case WaferMapPointerAction.Pan:
                _isPanning = true;
                _panButton = e.ChangedButton;
                _panStartPoint = e.GetPosition(this);
                _lastPanPoint = _panStartPoint;
                _panMoved = false;
                CaptureMouse();
                Cursor = Cursors.SizeAll;
                e.Handled = true;
                return;
        }
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        EndInteraction(e.ChangedButton);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var position = e.GetPosition(this);
        if (_isPanning)
        {
            HideCellToolTip();
            if (!_panMoved && WaferMapPointerGesture.IsClick(_panStartPoint.X, _panStartPoint.Y, position.X, position.Y, 4))
            {
                return;
            }

            _panMoved = true;
            Viewport.PanBy(position.X - _lastPanPoint.X, position.Y - _lastPanPoint.Y);
            _lastPanPoint = position;
            RaiseViewportChanged();
            RequestRender();
            e.Handled = true;
            return;
        }

        if (_isSelecting)
        {
            HideCellToolTip();
            _selectionEnd = position;
            RequestRender();
            e.Handled = true;
            return;
        }

        Cursor = (Keyboard.Modifiers & ModifierKeys.Control) != 0 ? Cursors.Cross : Cursors.SizeAll;
        RaiseCellHovered(HitTestIndex(position), position);
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isPanning && !_isSelecting)
        {
            RaiseCellHovered(null);
        }
    }

    private void HideCellToolTip()
    {
        _cellToolTip.IsOpen = false;
        _lastHoveredIndex = null;
    }
    private void EndInteraction(MouseButton button)
    {
        HideCellToolTip();
        if (_isPanning && _panButton == button)
        {
            var clickedWithoutMoving = button == MouseButton.Left &&
                !_panMoved &&
                WaferMapPointerGesture.IsClick(_panStartPoint.X, _panStartPoint.Y, _lastPanPoint.X, _lastPanPoint.Y, 4);
            var clickPoint = _panStartPoint;
            _isPanning = false;
            ReleaseMouseCapture();
            Cursor = (Keyboard.Modifiers & ModifierKeys.Control) != 0 ? Cursors.Cross : Cursors.SizeAll;
            RequestRender();

            if (clickedWithoutMoving)
            {
                ApplySelection(GetSingleSelection(clickPoint));
            }

            return;
        }

        if (_isSelecting && button == MouseButton.Left && Document is not null)
        {
            var clickedWithoutMoving = WaferMapPointerGesture.IsClick(
                _selectionStart.X,
                _selectionStart.Y,
                _selectionEnd.X,
                _selectionEnd.Y,
                4);
            _isSelecting = false;
            ReleaseMouseCapture();
            Cursor = (Keyboard.Modifiers & ModifierKeys.Control) != 0 ? Cursors.Cross : Cursors.SizeAll;

            IReadOnlyList<int> indices = clickedWithoutMoving
                ? GetSingleSelection(_selectionStart)
                : SelectionService.GetIndices(
                    Document,
                    Viewport,
                    _selectionStart.X,
                    _selectionStart.Y,
                    _selectionEnd.X,
                    _selectionEnd.Y,
                    _logicalViewportWidth,
                    _logicalViewportHeight);
            ApplySelection(indices, additive: true, toggle: clickedWithoutMoving);
        }
    }

    private IReadOnlyList<int> GetSingleSelection(Point position)
        => HitTestIndex(position) is { } index ? new[] { index } : Array.Empty<int>();

    private void ApplySelection(IReadOnlyList<int> indices, bool additive = false, bool toggle = false)
    {
        // Ctrl 框选叠加区域，Ctrl 单击切换单颗；普通单击仍替换选区。
        var selected = additive ? SelectionService.Combine(SelectedIndices, indices, toggle) : indices;
        SelectedIndices = selected.ToHashSet();
        SelectionChanged?.Invoke(this, new SelectionChangedEventArgs(selected));
        RequestRender();
    }

    private int? HitTestIndex(Point point)
        => Document is null
            ? null
            : WaferMapHitTester.HitTest(
                Document,
                Viewport,
                point.X,
                point.Y,
                _logicalViewportWidth,
                _logicalViewportHeight);

    private void RaiseCellHovered(int? cellIndex, Point? mousePosition = null)
    {
        if (_lastHoveredIndex == cellIndex)
        {
            if (cellIndex is not null && mousePosition is { } samePosition && _cellToolTip.IsOpen)
            {
                _cellToolTip.HorizontalOffset = samePosition.X + 16;
                _cellToolTip.VerticalOffset = samePosition.Y + 18;
            }

            return;
        }

        _lastHoveredIndex = cellIndex;
        RequestRender();
        if (cellIndex is not { } index || Document is null || (uint)index >= (uint)Document.CellCount)
        {
            HideCellToolTip();
            CellHovered?.Invoke(this, new CellHoveredEventArgs(null, -1, -1, string.Empty, BinCategory.NoDie, string.Empty));
            return;
        }

        var x = index % Document.Width;
        var y = index / Document.Width;
        var display = RotationMath.ToDisplay(
            x,
            y,
            Document.Width,
            Document.Height,
            Viewport.Rotation,
            Viewport.InvertX,
            Viewport.InvertY);
        var symbol = Document.GetSymbol(x, y);
        var rule = Rules.GetRule(symbol);
        var eventArgs = new CellHoveredEventArgs(
            index,
            x,
            y,
            symbol,
            rule.Category,
            rule.DisplayName,
            display.X,
            display.Y,
            rule.IncludeInStatistics,
            ActiveProfileName);
        CellHovered?.Invoke(this, eventArgs);

        if (mousePosition is { } tooltipPosition)
        {
            _cellToolTipText.Text = FormatCellToolTip(eventArgs);
            _cellToolTip.HorizontalOffset = tooltipPosition.X + 16;
            _cellToolTip.VerticalOffset = tooltipPosition.Y + 18;
            _cellToolTip.IsOpen = true;
        }
    }

    public static string FormatCellToolTip(CellHoveredEventArgs info)
        => string.Join(
            Environment.NewLine,
            $"Bin: {info.Symbol}",
            $"分类: {GetCategoryText(info.Category)}",
            $"显示名称: {info.DisplayName}",
            $"原始文件坐标: ({info.X}, {info.Y})",
            $"晶圆地图坐标: ({info.DisplayX}, {info.DisplayY})",
            $"参与统计: {(info.IncludeInStatistics ? "是" : "否")}");

    private static string GetCategoryText(BinCategory category) => category switch
    {
        BinCategory.NoDie => "无芯片",
        BinCategory.Pass => "Pass",
        BinCategory.Fail => "Fail",
        _ => "自定义"
    };
    private void DrawSelectionRectangle(SKCanvas canvas)
    {
        var left = (float)Math.Min(_selectionStart.X, _selectionEnd.X);
        var top = (float)Math.Min(_selectionStart.Y, _selectionEnd.Y);
        var right = (float)Math.Max(_selectionStart.X, _selectionEnd.X);
        var bottom = (float)Math.Max(_selectionStart.Y, _selectionEnd.Y);
        var rect = new SKRect(left, top, right, bottom);

        using var fillPaint = new SKPaint
        {
            Style = SKPaintStyle.Fill,
            Color = new SKColor(0x00, 0xE5, 0xFF, 40)
        };
        using var borderPaint = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = new SKColor(0x00, 0xE5, 0xFF),
            StrokeWidth = 1.5f,
            IsAntialias = true
        };

        canvas.DrawRect(rect, fillPaint);
        canvas.DrawRect(rect, borderPaint);
    }

    private bool TryInitialFit(bool notify = true, bool force = false)
    {
        if ((!force && !_needsInitialFit) || Document is null || _logicalViewportWidth <= 0 || _logicalViewportHeight <= 0)
        {
            return false;
        }

        var displaySize = RotationMath.GetDisplaySize(
            Document.Width,
            Document.Height,
            Viewport.Rotation,
            Viewport.InvertX,
            Viewport.InvertY);
        Viewport.Fit(displaySize.X, displaySize.Y, _logicalViewportWidth, _logicalViewportHeight);
        _needsInitialFit = false;
        if (notify)
        {
            RaiseViewportChanged();
            RequestRender();
        }

        return true;
    }

    private void CancelInteraction()
    {
        _isPanning = false;
        _isSelecting = false;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    private void RaiseViewportChanged()
        => ViewportChanged?.Invoke(this, EventArgs.Empty);
}

public sealed record CellHoveredEventArgs(
    int? CellIndex,
    int X,
    int Y,
    string Symbol,
    BinCategory Category,
    string DisplayName,
    int DisplayX = -1,
    int DisplayY = -1,
    bool IncludeInStatistics = true,
    string ProfileName = "");

public sealed record SelectionChangedEventArgs(IReadOnlyList<int> CellIndices);
