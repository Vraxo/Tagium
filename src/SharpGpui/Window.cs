namespace SharpGpui;

/// <summary>
/// A registered hitbox created during the Prepaint phase for pointer hit testing.
/// </summary>
public sealed record Hitbox(
    int Id,
    Bounds Bounds,
    Bounds ContentMask,
    CursorStyle Cursor,
    Action<MouseDownEvent>? OnMouseDown,
    Action? OnClick,
    Action<MouseMoveEvent>? OnDrag = null,
    Action<MouseUpEvent>? OnDragEnd = null,
    string? ScrollKey = null,
    Action<ScrollWheelEvent>? OnScrollWheel = null,
    ScrollbarMetrics? Scrollbar = null,
    FocusHandle? FocusHandle = null);

/// <summary>
/// Handle to a focusable element inside a <see cref="Window"/>.
/// </summary>
public sealed class FocusHandle
{
    public ulong Id { get; }

    internal FocusHandle(ulong id) => Id = id;
}

/// <summary>
/// GPUI-style Window managing the 3-phase render pipeline (RequestLayout -> Prepaint -> Paint),
/// hit testing, focus, and the backend-neutral <see cref="Scene"/>.
/// </summary>
public sealed class Window : IDisposable
{
    private readonly IPlatformWindow _platformWindow;
    private readonly GpuiApp _app;
    private readonly Scene _scene = new();
    private readonly List<Hitbox> _hitboxes = [];
    private readonly List<Hitbox> _scrollbarHitboxes = [];
    private readonly Dictionary<string, Point> _scrollOffsets = [];
    private readonly Dictionary<string, Point> _maxScrollOffsets = [];
    private readonly Queue<Action> _deferredActions = new();
    private readonly object _renderSync = new();
    private Hitbox? _activeDragHitbox;
    private string? _activeScrollbarKey;
    private ScrollbarMetrics? _activeScrollbar;
    private string? _hoveredScrollbarKey;
    private float _scrollbarDragStartPointer;
    private float _scrollbarDragStartOffset;
    private bool _disposed;

    private const float WheelPixelsPerUnit = 60f;
    private int _nextHitboxId;
    private ulong _nextFocusId = 1;

    public IPlatformWindow PlatformWindow => _platformWindow;
    public ITextSystem TextSystem => _platformWindow.RenderBackend.TextSystem;
    public Scene Scene => _scene;
    public Size ViewportSize => _platformWindow.ViewportSize;
    public float ScaleFactor => _platformWindow.ScaleFactor;
    public WindowAppearance Appearance
    {
        get => _platformWindow.Appearance;
        set => _platformWindow.Appearance = value;
    }
    public Hsla BackgroundColor { get; set; } = Hsla.FromHex(0x111114);
    public Point MousePosition { get; private set; }
    public FocusHandle? FocusedHandle { get; private set; }
    public string DefaultFontFamily { get; set; } = "Segoe UI";
    public float DefaultFontSize { get; set; } = 14f;
    public Hsla DefaultTextColor { get; set; } = Hsla.FromHex(0xF1F1F5);
    public ScrollbarStyle? DefaultScrollbarStyle { get; set; }

    internal IRender? RootView { get; set; }

    internal Window(IPlatformWindow platformWindow, GpuiApp app)
    {
        _platformWindow = platformWindow;
        _app = app;

        _platformWindow.FrameRequested += RenderFrame;
        _platformWindow.Resized += (size, scale) =>
        {
            _platformWindow.RenderBackend.Resize((int)MathF.Max(1, size.Width), (int)MathF.Max(1, size.Height), scale);
            _platformWindow.RequestFrame();
        };
        _platformWindow.MouseMove += HandleMouseMove;
        _platformWindow.MouseDown += HandleMouseDown;
        _platformWindow.MouseUp += HandleMouseUp;
        _platformWindow.ScrollWheel += HandleScrollWheel;
        _platformWindow.KeyDown += HandleKeyDown;
        if (_platformWindow is ITextInputPlatformWindow textInputWindow)
        {
            textInputWindow.TextInput += HandleTextInput;
            textInputWindow.KeyUp += HandleKeyUp;
        }
    }

    public FocusHandle NewFocusHandle() => new(_nextFocusId++);

    public void Focus(FocusHandle? handle)
    {
        var changed = FocusedHandle?.Id != handle?.Id;
        FocusedHandle = handle;
        if (changed)
        {
            _app.DispatchFocusChanged(this, handle);
        }
        Refresh();
    }

    public bool IsFocused(FocusHandle handle) => FocusedHandle?.Id == handle.Id;

    public void Refresh() => _platformWindow.RequestFrame();

    /// <summary>
    /// Queues work for the window's render path. Timers and other background producers use this
    /// instead of mutating view state while the native window is rendering.
    /// </summary>
    public void Dispatch(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (_disposed)
        {
            return;
        }

        lock (_deferredActions)
        {
            _deferredActions.Enqueue(action);
        }
        RequestFrame();
    }

    /// <summary>
    /// Current scroll offset for a scroll container registered with
    /// <c>Div.ScrollKey(...)</c>. Offsets live in the window (element state),
    /// so they survive the element tree being rebuilt on every frame.
    /// </summary>
    public Point GetScrollOffset(string key) => _scrollOffsets.GetValueOrDefault(key);

    public void SetScrollOffset(string key, Point offset) =>
        _scrollOffsets[key] = ClampOffset(key, offset);

    internal bool IsScrollbarHovered(string key) => _hoveredScrollbarKey == key;

    internal bool IsScrollbarActive(string key) => _activeScrollbarKey == key;

    /// <summary>
    /// Records the maximum scroll offset for a container (computed during
    /// layout/prepaint from its content extent), clamps the stored offset
    /// into range, and returns the effective offset to apply this frame.
    /// </summary>
    internal Point RegisterScrollExtent(string key, Point maxOffset)
    {
        _maxScrollOffsets[key] = new Point(Math.Max(0, maxOffset.X), Math.Max(0, maxOffset.Y));
        var clamped = ClampOffset(key, GetScrollOffset(key));
        _scrollOffsets[key] = clamped;
        return clamped;
    }

    private Point ClampOffset(string key, Point offset)
    {
        if (!_maxScrollOffsets.TryGetValue(key, out var max))
        {
            return new Point(Math.Max(0, offset.X), Math.Max(0, offset.Y));
        }

        return new Point(
            Math.Clamp(offset.X, 0, max.X),
            Math.Clamp(offset.Y, 0, max.Y));
    }

    public Hitbox InsertHitbox(
        Bounds bounds,
        Bounds contentMask,
        CursorStyle cursor,
        Action<MouseDownEvent>? onMouseDown,
        Action? onClick,
        Action<MouseMoveEvent>? onDrag = null,
        Action<MouseUpEvent>? onDragEnd = null,
        string? scrollKey = null,
        Action<ScrollWheelEvent>? onScrollWheel = null,
        ScrollbarMetrics? scrollbar = null,
        FocusHandle? focusHandle = null)
    {
        var hitbox = new Hitbox(_nextHitboxId++, bounds, contentMask, cursor, onMouseDown, onClick, onDrag, onDragEnd, scrollKey, onScrollWheel, scrollbar, focusHandle);
        _hitboxes.Add(hitbox);
        if (scrollbar is not null)
        {
            _scrollbarHitboxes.Add(hitbox);
        }
        return hitbox;
    }

    public void RenderFrame()
    {
        lock (_renderSync)
        {
            DrainDeferredActions();
            if (RootView is null || _disposed) return;

            RenderFrameCore();
        }
    }

    private void RenderFrameCore()
    {
        var viewport = Bounds.FromXYWH(0, 0, ViewportSize.Width, ViewportSize.Height);
        _scene.Clear();
        _hitboxes.Clear();
        _scrollbarHitboxes.Clear();
        _nextHitboxId = 0;

        // Phase 1: Render view -> element tree
        var element = RootView!.Render(this);

        // Phase 2: RequestLayout (compute sizes from style constraints)
        var measured = element.RequestLayout(this, viewport.Size);
        var rootSize = new Size(
            viewport.Width > 0 ? viewport.Width : measured.Width,
            viewport.Height > 0 ? viewport.Height : measured.Height);
        var rootBounds = Bounds.FromXYWH(0, 0, rootSize.Width, rootSize.Height);

        // Phase 3: Prepaint (resolve bounds, hitboxes, masks)
        element.Prepaint(this, rootBounds, viewport, DefaultTextColor, DefaultFontSize, DefaultFontFamily, FontWeight.Normal);

        // Phase 4: Paint (emit backend-neutral Scene primitives)
        element.Paint(this, _scene);

        // Submit scene to backend
        _platformWindow.RenderBackend.Render(_scene, BackgroundColor);
        _platformWindow.RenderBackend.Present();
    }

    private void DrainDeferredActions()
    {
        while (true)
        {
            Action? action;
            lock (_deferredActions)
            {
                if (_deferredActions.Count == 0)
                {
                    return;
                }
                action = _deferredActions.Dequeue();
            }
            action();
        }
    }

    private void HandleMouseDown(MouseDownEvent evt)
    {
        MousePosition = evt.Position;
        FocusHandle? nextFocus = null;
        var hit = false;
        // Hit test in reverse paint order (topmost element wins)
        for (var i = _hitboxes.Count - 1; i >= 0; i--)
        {
            var hb = _hitboxes[i];
            if (!hb.ContentMask.Contains(evt.Position) || !hb.Bounds.Contains(evt.Position))
            {
                continue;
            }

            hit = true;
            nextFocus = hb.FocusHandle;
            if (evt.Button == MouseButton.Left)
            {
                // Blur/commit before a clicked navigation or command changes the shell state.
                Focus(nextFocus);
            }
            if (evt.Button == MouseButton.Left &&
                hb.Scrollbar is { } scrollbar &&
                hb.ScrollKey is { } scrollKey)
            {
                BeginScrollbarDrag(scrollKey, scrollbar, evt.Position);
                break;
            }

            if (hb.OnDrag is not null)
            {
                _activeDragHitbox = hb;
            }
            hb.OnMouseDown?.Invoke(evt);
            if (evt.Button == MouseButton.Left && hb.OnClick is not null)
            {
                hb.OnClick();
                Refresh();
            }
            break;
        }

        // A left click on empty space is a blur, just as it is for an HTML input.
        if (evt.Button == MouseButton.Left && !hit)
        {
            Focus(null);
        }
    }

    private void HandleMouseMove(MouseMoveEvent evt)
    {
        MousePosition = evt.Position;
        if (_activeScrollbarKey is { } activeKey && _activeScrollbar is { } activeScrollbar)
        {
            DragScrollbar(activeKey, activeScrollbar, evt.Position);
            Refresh();
            return;
        }

        if (_activeDragHitbox?.OnDrag is { } onDrag)
        {
            onDrag(evt);
            Refresh();
            return;
        }

        UpdateScrollbarHover();
    }

    private void HandleMouseUp(MouseUpEvent evt)
    {
        if (_activeScrollbarKey is not null)
        {
            _activeScrollbarKey = null;
            _activeScrollbar = null;
            Refresh();
        }

        if (_activeDragHitbox is { } hitbox)
        {
            _activeDragHitbox = null;
            hitbox.OnDragEnd?.Invoke(evt);
            Refresh();
        }
    }

    private void UpdateScrollbarHover()
    {
        string? hoveredKey = null;
        for (var i = _scrollbarHitboxes.Count - 1; i >= 0; i--)
        {
            var hb = _scrollbarHitboxes[i];
            if (hb.ScrollKey is null)
            {
                continue;
            }

            if (hb.Bounds.Contains(MousePosition) && hb.ContentMask.Contains(MousePosition))
            {
                hoveredKey = hb.ScrollKey;
                break;
            }
        }

        if (_hoveredScrollbarKey == hoveredKey)
        {
            return;
        }

        _hoveredScrollbarKey = hoveredKey;
        Refresh();
    }

    private void BeginScrollbarDrag(string key, ScrollbarMetrics scrollbar, Point position)
    {
        _activeDragHitbox = null;
        _activeScrollbarKey = key;
        _activeScrollbar = scrollbar;
        _hoveredScrollbarKey = key;

        var pointer = AxisPosition(position, scrollbar.IsVertical);
        var thumbStart = ThumbStart(scrollbar);
        var thumbLength = ThumbLength(scrollbar);
        var offset = GetScrollOffset(key);
        var axisOffset = scrollbar.IsVertical ? offset.Y : offset.X;

        // Clicking the track moves the thumb's center to the pointer. Clicking
        // the thumb itself preserves the grab point for a precise drag.
        if (pointer < thumbStart || pointer > thumbStart + thumbLength)
        {
            var travel = MathF.Max(0, TrackLength(scrollbar) - thumbLength);
            var ratio = travel > 0
                ? Math.Clamp((pointer - TrackStart(scrollbar) - thumbLength * 0.5f) / travel, 0f, 1f)
                : 0f;
            axisOffset = ratio * scrollbar.MaxOffset;
            SetScrollbarOffset(key, scrollbar, axisOffset);
        }

        _scrollbarDragStartPointer = pointer;
        _scrollbarDragStartOffset = axisOffset;
    }

    private void DragScrollbar(string key, ScrollbarMetrics scrollbar, Point position)
    {
        var travel = TrackLength(scrollbar) - ThumbLength(scrollbar);
        if (travel <= 0)
        {
            return;
        }

        var delta = AxisPosition(position, scrollbar.IsVertical) - _scrollbarDragStartPointer;
        var offset = Math.Clamp(
            _scrollbarDragStartOffset + delta / travel * scrollbar.MaxOffset,
            0f,
            scrollbar.MaxOffset);
        SetScrollbarOffset(key, scrollbar, offset);
    }

    private void SetScrollbarOffset(string key, ScrollbarMetrics scrollbar, float offset)
    {
        var current = GetScrollOffset(key);
        SetScrollOffset(key, scrollbar.IsVertical
            ? new Point(current.X, offset)
            : new Point(offset, current.Y));
    }

    private static float AxisPosition(Point position, bool isVertical) =>
        isVertical ? position.Y : position.X;

    private static float TrackStart(ScrollbarMetrics scrollbar) =>
        scrollbar.IsVertical ? scrollbar.Track.Top : scrollbar.Track.Left;

    private static float TrackLength(ScrollbarMetrics scrollbar) =>
        scrollbar.IsVertical ? scrollbar.Track.Height : scrollbar.Track.Width;

    private static float ThumbStart(ScrollbarMetrics scrollbar) =>
        scrollbar.IsVertical ? scrollbar.Thumb.Top : scrollbar.Thumb.Left;

    private static float ThumbLength(ScrollbarMetrics scrollbar) =>
        scrollbar.IsVertical ? scrollbar.Thumb.Height : scrollbar.Thumb.Width;

    private void HandleScrollWheel(ScrollWheelEvent evt)
    {
        // Topmost scroll container under the pointer wins; non-scrollable
        // hitboxes (tiles, buttons) are skipped so wheel-over-content still
        // scrolls the enclosing container.
        for (var i = _hitboxes.Count - 1; i >= 0; i--)
        {
            var hb = _hitboxes[i];
            if (hb.ScrollKey is null)
            {
                continue;
            }

            if (!hb.Bounds.Contains(evt.Position) || !hb.ContentMask.Contains(evt.Position))
            {
                continue;
            }

            var current = GetScrollOffset(hb.ScrollKey);
            SetScrollOffset(hb.ScrollKey, new Point(
                current.X - (evt.Delta.X * WheelPixelsPerUnit),
                current.Y - (evt.Delta.Y * WheelPixelsPerUnit)));
            hb.OnScrollWheel?.Invoke(evt);
            Refresh();
            break;
        }
    }

    private void HandleKeyDown(KeyDownEvent evt)
    {
        _app.DispatchKeyDown(this, evt);
    }

    private void HandleTextInput(TextInputEvent evt)
    {
        _app.DispatchTextInput(this, evt);
    }

    private void HandleKeyUp(KeyUpEvent evt)
    {
        _app.DispatchKeyUp(this, evt);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _platformWindow.Dispose();
    }
}

/// <summary>
/// Top-level GPUI application owning all entities, observers, event subscriptions, and windows.
/// </summary>
public sealed class GpuiApp : IDisposable
{
    private readonly IPlatform _platform;
    private readonly Dictionary<EntityId, object> _entities = [];
    private readonly Dictionary<EntityId, List<Action>> _observers = [];
    private readonly Dictionary<(EntityId, Type), List<Delegate>> _subscribers = [];
    private readonly List<Window> _windows = [];
    private readonly List<Action<Window, KeyDownEvent>> _keyHandlers = [];
    private readonly List<Action<Window, KeyUpEvent>> _keyUpHandlers = [];
    private readonly List<Action<Window, TextInputEvent>> _textInputHandlers = [];
    private readonly List<Action<Window, FocusHandle?>> _focusHandlers = [];
    private ulong _nextEntityId = 1;

    public IPlatform Platform => _platform;

    public GpuiApp(IPlatform platform) => _platform = platform;

    public Entity<T> NewEntity<T>(Func<Context<T>, T> factory) where T : class
    {
        var id = new EntityId(_nextEntityId++);
        var cx = new Context<T>(this, id);
        var instance = factory(cx);
        _entities[id] = instance;
        return new Entity<T>(id, this);
    }

    public bool ContainsEntity(EntityId id) => _entities.ContainsKey(id);

    internal T ReadEntity<T>(EntityId id) where T : class => (T)_entities[id];

    internal void UpdateEntity<T>(EntityId id, Action<T, Context<T>> updater) where T : class
    {
        var cx = new Context<T>(this, id);
        updater((T)_entities[id], cx);
    }

    internal TResult UpdateEntity<T, TResult>(EntityId id, Func<T, Context<T>, TResult> updater) where T : class
    {
        var cx = new Context<T>(this, id);
        return updater((T)_entities[id], cx);
    }

    public void NotifyEntity(EntityId id)
    {
        if (_observers.TryGetValue(id, out var list))
        {
            foreach (var observer in list.ToArray())
            {
                observer();
            }
        }
        RefreshAllWindows();
    }

    internal void EmitEvent<TEvent>(EntityId id, TEvent evt)
    {
        if (_subscribers.TryGetValue((id, typeof(TEvent)), out var list))
        {
            foreach (var sub in list.ToArray())
            {
                ((Action<TEvent>)sub)(evt);
            }
        }
    }

    internal Subscription AddObserver(EntityId targetId, Action callback)
    {
        if (!_observers.TryGetValue(targetId, out var list))
        {
            list = [];
            _observers[targetId] = list;
        }
        list.Add(callback);
        return new Subscription(() => list.Remove(callback));
    }

    internal Subscription AddSubscriber<TEvent>(EntityId targetId, Action<TEvent> callback)
    {
        var key = (targetId, typeof(TEvent));
        if (!_subscribers.TryGetValue(key, out var list))
        {
            list = [];
            _subscribers[key] = list;
        }
        list.Add(callback);
        return new Subscription(() => list.Remove(callback));
    }

    public void OnKeyDown(Action<Window, KeyDownEvent> handler) => _keyHandlers.Add(handler);
    public void OnKeyUp(Action<Window, KeyUpEvent> handler) => _keyUpHandlers.Add(handler);
    public void OnTextInput(Action<Window, TextInputEvent> handler) => _textInputHandlers.Add(handler);
    public void OnFocusChanged(Action<Window, FocusHandle?> handler) => _focusHandlers.Add(handler);

    internal void DispatchKeyDown(Window window, KeyDownEvent evt)
    {
        foreach (var handler in _keyHandlers.ToArray())
        {
            handler(window, evt);
        }
    }

    internal void DispatchKeyUp(Window window, KeyUpEvent evt)
    {
        foreach (var handler in _keyUpHandlers.ToArray())
        {
            handler(window, evt);
        }
    }

    internal void DispatchTextInput(Window window, TextInputEvent evt)
    {
        foreach (var handler in _textInputHandlers.ToArray())
        {
            handler(window, evt);
        }
    }

    internal void DispatchFocusChanged(Window window, FocusHandle? handle)
    {
        foreach (var handler in _focusHandlers.ToArray())
        {
            handler(window, handle);
        }
    }

    public Window OpenWindow(WindowOptions options, Func<Window, IRender> rootFactory)
    {
        var platformWindow = _platform.OpenWindow(options);
        var window = new Window(platformWindow, this);
        window.RootView = rootFactory(window);
        _windows.Add(window);
        return window;
    }

    public void RefreshAllWindows()
    {
        foreach (var window in _windows)
        {
            window.Refresh();
        }
    }

    public void Run(Action<GpuiApp> onReady) => _platform.Run(() => onReady(this));

    public void Quit() => _platform.Quit();

    public void Dispose()
    {
        foreach (var window in _windows)
        {
            window.Dispose();
        }
        _windows.Clear();
        _platform.Dispose();
    }
}
