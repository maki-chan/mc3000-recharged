using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mc3000Recharged.App.Controls;
using Mc3000Recharged.App.Enums;
using Mc3000Recharged.Core.Client;
using SkiaSharp;

namespace Mc3000Recharged.App.Charts;

/// <summary>
/// The large chart. The mouse wheel zooms the time, dragging moves it, and dragging a vertical axis changes its scale. A double-click
/// on an axis makes it automatic again.
/// </summary>
internal sealed class ChartSurface : Control
{
    #region Constants

    private const int DoubleClick = 2;

    /// <summary>The smallest movement that is drawn, in pixels. Moving in steps of whole pixels would not look smooth.</summary>
    private const double SmallestMovement = 0.25;

    /// <summary>Without animations, the chart is only drawn again after a movement of this size.</summary>
    private const double SmallestJump = 1;

    #endregion

    #region Fields

    public static readonly StyledProperty<ChartModel?> ModelProperty = AvaloniaProperty.Register<ChartSurface, ChartModel?>(nameof(Model));

    /// <summary>Explains the vertical axes.</summary>
    public static readonly StyledProperty<string?> StretchHintProperty = AvaloniaProperty.Register<ChartSurface, string?>(nameof(StretchHint));

    /// <summary>Explains the horizontal axis.</summary>
    public static readonly StyledProperty<string?> TimeHintProperty = AvaloniaProperty.Register<ChartSurface, string?>(nameof(TimeHint));

    private static readonly Cursor AxisCursor = new(StandardCursorType.SizeNorthSouth);
    private static readonly Cursor MoveCursor = new(StandardCursorType.SizeWestEast);

    /// <summary>After this time without any movement of the page, the mouse wheel zooms the chart below it.</summary>
    private static readonly TimeSpan ScrollPause = TimeSpan.FromMilliseconds(300);

    /// <summary>After this time with the same size, all details are drawn again.</summary>
    private static readonly TimeSpan ResizePause = TimeSpan.FromMilliseconds(150);

    /// <summary>If less than this is left, the next frame of the window is early enough.</summary>
    private static readonly TimeSpan MinimumDelay = TimeSpan.FromMilliseconds(30);

    /// <summary>A curve stands out after this time below the mouse, so that the chart does not flicker while the mouse only crosses it.</summary>
    private static readonly TimeSpan HighlightDelay = TimeSpan.FromMilliseconds(20);

    /// <summary>Longer, so that the other curves do not appear for a moment on the way from one curve to the next.</summary>
    private static readonly TimeSpan HighlightEndDelay = TimeSpan.FromMilliseconds(100);

    private readonly ChartPlot _plot = new();

    /// <summary>Waits until something has visibly moved. With a long time range, that needs only a few frames per minute.</summary>
    private readonly DispatcherTimer _timer = new();

    /// <summary>Runs until the size has not changed for a moment.</summary>
    private readonly DispatcherTimer _resizeTimer = new() { Interval = ResizePause };

    /// <summary>Runs until <see cref="_nextHighlight"/> stands out. The drawing of moving curves must not delay it.</summary>
    private readonly DispatcherTimer _highlightTimer = new(DispatcherPriority.Input);

    private bool _isFrameRequested;
    private ChartColors? _colors;

    /// <summary>What was drawn last. Null if it has to be drawn again in any case.</summary>
    private ChartFrame? _frame;

    /// <summary>What the user sees. Its curves are already calculated, so it is fast to find the one below the mouse.</summary>
    private ChartFrame? _visibleFrame;

    /// <summary>What was below the mouse at last.</summary>
    private ChartHighlight? _nextHighlight;

    /// <summary>Where the user began to move the chart. Null if it is not moved.</summary>
    private Point? _moveStart;

    /// <summary>The axis that the user drags. Null if there is none.</summary>
    private ChartAxis? _draggedAxis;

    /// <summary>Scrolls the page if the window is too small. Null if there is none.</summary>
    private ScrollViewer? _page;

    /// <summary>When the page was scrolled for the last time.</summary>
    private long _scrolledAt;

    #endregion

    #region Events

    /// <summary>Raised if the mouse is somewhere else, or if other values are below it.</summary>
    internal event EventHandler? ReadoutChanged;

    #endregion

    #region Properties

    public ChartModel? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    public string? StretchHint
    {
        get => GetValue(StretchHintProperty);
        set => SetValue(StretchHintProperty, value);
    }

    public string? TimeHint
    {
        get => GetValue(TimeHintProperty);
        set => SetValue(TimeHintProperty, value);
    }

    /// <summary>The current layout of the chart. Null before it was drawn for the first time.</summary>
    internal ChartFrame? Frame => _frame ?? CreateFrame();

    /// <summary>The values below the mouse. Null if it is not above the curves.</summary>
    internal ChartReadout? Readout => Pointer is { } pointer && _draggedAxis is null && Frame is { } frame ? Model?.Read(frame, pointer) : null;

    /// <summary>The values next to stacked fields or above them: those below the mouse, or the latest ones if it is not above the curves.</summary>
    internal IReadOnlyList<SlotReadout> Values => Readout?.Slots ?? (Frame is { } frame ? Model?.ReadEnd(frame) : null) ?? [];

    /// <summary>The position of the mouse. Null if it is outside.</summary>
    private Point? Pointer { get; set; }

    /// <summary>False if nobody could see the movement, or if the user does not want any.</summary>
    private bool CanAnimate => IsEffectivelyVisible
        && TopLevel.GetTopLevel(this) is { } topLevel and not Window { WindowState: WindowState.Minimized }
        && topLevel.IsVisible
        && !SystemMotion.IsReduced;

    #endregion

    #region Constructors

    public ChartSurface()
    {
        ActualThemeVariantChanged += (_, _) => Redraw();
        _timer.Tick += (_, _) => Update();
        _resizeTimer.Tick += (_, _) =>
        {
            _resizeTimer.Stop();
            Redraw();
        };
        _highlightTimer.Tick += (_, _) =>
        {
            _highlightTimer.Stop();
            Model?.Highlight = _nextHighlight;
        };
    }

    #endregion

    #region Public Methods

    public override void Render(DrawingContext context)
    {
        // Otherwise, the mouse would only be noticed above the lines.
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        _frame = CreateFrame();
        _visibleFrame = _frame;

        if (_frame is { } frame)
        {
            context.Custom(new ChartDrawing(_plot, frame));
        }
    }

    #endregion

    #region Protected Methods

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ModelProperty)
        {
            var (oldModel, newModel) = change.GetOldAndNewValue<ChartModel?>();
            oldModel?.Changed -= OnModelChanged;
            newModel?.Changed += OnModelChanged;
            _visibleFrame = null;
            _highlightTimer.Stop();
            Redraw();
        }
        else if (change.Property == BoundsProperty)
        {
            _resizeTimer.Stop();
            _resizeTimer.Start();
            Redraw();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _page = this.FindAncestorOfType<ScrollViewer>();
        _page?.ScrollChanged += OnPageScrolled;
        Redraw();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _page?.ScrollChanged -= OnPageScrolled;
        _page = null;
        _timer.Stop();
        _resizeTimer.Stop();
        _highlightTimer.Stop();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        // The page goes on scrolling if it has moved the chart below the mouse.
        if (Stopwatch.GetElapsedTime(_scrolledAt) < ScrollPause)
        {
            _scrolledAt = Stopwatch.GetTimestamp();

            return;
        }

        if (Frame is { IsDrawable: true } frame && _moveStart is null)
        {
            var x = Math.Clamp(e.GetPosition(this).X, frame.Plot.Left, frame.Plot.Right);
            Model?.Zoom(frame.GetSeconds(x), e.Delta.Y);
            e.Handled = true;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        if (!e.Properties.IsLeftButtonPressed || Model is not { } model || Frame is not { IsDrawable: true } frame)
        {
            return;
        }

        e.Handled = true;
        _highlightTimer.Stop();
        var position = e.GetPosition(this);
        var axis = frame.FindAxis(position);

        if (e.ClickCount == DoubleClick)
        {
            Reset(model, frame, position, axis);

            return;
        }

        if (axis is { } dragged)
        {
            _draggedAxis = dragged;
            model.BeginDrag(dragged.Quantity, frame.GetAxisPosition(dragged, position.Y));
        }
        else
        {
            _moveStart = position;
            model.BeginMove();
        }

        e.Pointer.Capture(this);
        ReadoutChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        if (Model is not { } model || Frame is not { IsDrawable: true } frame)
        {
            return;
        }

        var position = e.GetPosition(this);
        Pointer = position;

        if (_draggedAxis is { } axis)
        {
            model.Drag(axis.Quantity, frame.GetAxisPosition(axis, position.Y));
        }
        else if (_moveStart is { } start)
        {
            Cursor = MoveCursor;
            model.Move((position.X - start.X) / frame.Plot.Width);
        }
        else
        {
            ShowHint(frame, position);
            PrepareHighlight(model, position);
        }

        ReadoutChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        EndDrag();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Pointer = null;
        _highlightTimer.Stop();
        Model?.Highlight = null;
        ReadoutChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion

    #region Private Methods

    private void OnPageScrolled(object? sender, ScrollChangedEventArgs e)
    {
        if (e.OffsetDelta != default)
        {
            _scrolledAt = Stopwatch.GetTimestamp();
        }
    }

    private static void Reset(ChartModel model, ChartFrame frame, Point position, ChartAxis? axis)
    {
        if (axis is { Quantity: var quantity })
        {
            model.ResetAxis(quantity);
        }
        else if (position.Y > frame.Plot.Bottom)
        {
            model.ResetTime();
        }
    }

    private void ShowHint(ChartFrame frame, Point position)
    {
        var axis = frame.FindAxis(position);
        Cursor = axis is null ? Cursor.Default : AxisCursor;
        var timeHint = position.Y > frame.Plot.Bottom ? TimeHint : null;
        ToolTip.SetTip(this, axis is null ? timeHint : StretchHint);
    }

    /// <summary>Lets the curve below the mouse stand out in a moment. Moving along the curve does not make it take longer.</summary>
    private void PrepareHighlight(ChartModel model, Point position)
    {
        var highlight = _visibleFrame?.FindHighlight(position);

        if (highlight == model.Highlight)
        {
            _highlightTimer.Stop();
        }
        else if (highlight != _nextHighlight || !_highlightTimer.IsEnabled)
        {
            _highlightTimer.Stop();
            _highlightTimer.Interval = highlight is null ? HighlightEndDelay : HighlightDelay;
            _highlightTimer.Start();
        }

        _nextHighlight = highlight;
    }

    private void EndDrag()
    {
        if (_draggedAxis is { Quantity: var quantity })
        {
            _draggedAxis = null;
            Model?.EndDrag(quantity);
        }

        if (_moveStart is not null)
        {
            _moveStart = null;
            Model?.EndMove();
        }

        Cursor = Cursor.Default;
    }

    private void OnModelChanged(object? sender, EventArgs e) => Update();

    /// <summary>Draws the chart again if something has visibly changed, and decides when to look the next time.</summary>
    private void Update()
    {
        _timer.Stop();
        var isAnimated = CanAnimate;
        Model?.IsAnimated = isAnimated;

        // The curves also move below a mouse that rests, for example if an axis gets another range.
        if (Model is { } model && Pointer is { } pointer && _draggedAxis is null && _moveStart is null)
        {
            PrepareHighlight(model, pointer);
        }

        var frame = CreateFrame();

        // With a long time range, most readings do not change a single pixel.
        if (_frame is null || frame is null || !frame.LooksLike(_frame, isAnimated ? SmallestMovement : SmallestJump))
        {
            _frame = null;
            InvalidateVisual();
            ReadoutChanged?.Invoke(this, EventArgs.Empty);
        }
        else if (frame.IsStacked)
        {
            // The values next to the fields or above them are more precise than the curves.
            ReadoutChanged?.Invoke(this, EventArgs.Empty);
        }

        if (isAnimated && frame is not null && Model?.GetDelay(frame, SmallestMovement) is { } delay)
        {
            RequestUpdate(delay);
        }
    }

    private void RequestUpdate(TimeSpan delay)
    {
        if (delay >= MinimumDelay)
        {
            _timer.Interval = delay;
            _timer.Start();
        }
        else if (!_isFrameRequested && TopLevel.GetTopLevel(this) is { } topLevel)
        {
            _isFrameRequested = true;
            topLevel.RequestAnimationFrame(OnFrame);
        }
    }

    private void OnFrame(TimeSpan time)
    {
        _isFrameRequested = false;
        Update();
    }

    /// <summary>Draws the chart with the colors of the current theme.</summary>
    private void Redraw()
    {
        _colors = null;
        _frame = null;
        InvalidateVisual();
        ReadoutChanged?.Invoke(this, EventArgs.Empty);
    }

    private ChartFrame? CreateFrame()
    {
        _colors ??= FindColors();

        var frame = _colors is { } colors ? Model?.CreateFrame(Bounds.Size, colors) : null;

        return frame is null ? null : frame with { IsResizing = _resizeTimer.IsEnabled };
    }

    /// <summary>Returns null as long as the chart is not part of a window.</summary>
    private ChartColors? FindColors()
    {
        if (TopLevel.GetTopLevel(this) is null)
        {
            return null;
        }

        return new ChartColors(
            FindColor("TextBrush"),
            FindColor("MutedTextBrush"),
            FindColor("GridBrush"),
            FindColor("CardBrush"),
            QuantityExtensions.Each.ToDictionary(quantity => quantity, quantity => FindColor(quantity.BrushKey)),
            [.. Enumerable.Range(1, Mc3000Client.SlotCount).Select(number => FindColor($"Slot{number}Brush"))]);
    }

    private SKColor FindColor(string key)
    {
        return this.TryFindResource(key, ActualThemeVariant, out var resource) && resource is ISolidColorBrush { Color: var color }
            ? new SKColor(color.R, color.G, color.B, color.A)
            : SKColor.Empty;
    }

    #endregion
}
