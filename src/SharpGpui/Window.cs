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
    Action<ScrollWheelEvent>? OnScrollWheel = null);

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
    private readonly Dictionary<string, Point> _scrollOffsets = [];
    private readonly Dictionary<string, Point> _maxScrollOffsets = [];
    private Hitbox? _activeDragHitbox;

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
    }

    public FocusHandle NewFocusHandle() => new(_nextFocusId++);

    public void Focus(FocusHandle handle)
    {
        FocusedHandle = handle;
        Refresh();
    }

    public bool IsFocused(FocusHandle handle) => FocusedHandle?.Id == handle.Id;

    public void Refresh() => _platformWindow.RequestFrame();

    /// <summary>
    /// Current scroll offset for a scroll container registered with
    /// <c>Div.ScrollKey(...)</c>. Offsets live in the window (element state),
    /// so they survive the element tree being rebuilt on every frame.
    /// </summary>
    public Point GetScrollOffset(string key) => _scrollOffsets.GetValueOrDefault(key);

    public void SetScrollOffset(string key, Point offset) =>
        _scrollOffsets[key] = ClampOffset(key, offset);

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
        Action<ScrollWheelEvent>? onScrollWheel = null)
    {
        var hitbox = new Hitbox(_nextHitboxId++, bounds, contentMask, cursor, onMouseDown, onClick, onDrag, onDragEnd, scrollKey, onScrollWheel);
        _hitboxes.Add(hitbox);
        return hitbox;
    }

    public void RenderFrame()
    {
        if (RootView is null) return;

        var viewport = Bounds.FromXYWH(0, 0, ViewportSize.Width, ViewportSize.Height);
        _scene.Clear();
        _hitboxes.Clear();
        _nextHitboxId = 0;

        // Phase 1: Render view -> element tree
        var element = RootView.Render(this);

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

    private void HandleMouseDown(MouseDownEvent evt)
    {
        MousePosition = evt.Position;
        // Hit test in reverse paint order (topmost element wins)
        for (var i = _hitboxes.Count - 1; i >= 0; i--)
        {
            var hb = _hitboxes[i];
            if (hb.ContentMask.Contains(evt.Position) && hb.Bounds.Contains(evt.Position))
            {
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
        }
    }

    private void HandleMouseMove(MouseMoveEvent evt)
    {
        MousePosition = evt.Position;
        if (_activeDragHitbox?.OnDrag is { } onDrag)
        {
            onDrag(evt);
            Refresh();
        }
    }

    private void HandleMouseUp(MouseUpEvent evt)
    {
        if (_activeDragHitbox is { } hitbox)
        {
            _activeDragHitbox = null;
            hitbox.OnDragEnd?.Invoke(evt);
            Refresh();
        }
    }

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

    public void Dispose()
    {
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

    internal void DispatchKeyDown(Window window, KeyDownEvent evt)
    {
        foreach (var handler in _keyHandlers.ToArray())
        {
            handler(window, evt);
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
