namespace SharpGpui;

/// <summary>
/// Stable identifier for a managed entity inside a <see cref="GpuiApp"/>.
/// </summary>
public readonly record struct EntityId(ulong Value)
{
    public override string ToString() => $"EntityId({Value})";
}

/// <summary>
/// A disposable subscription handle analogous to GPUI's Subscription.
/// </summary>
public sealed class Subscription : IDisposable
{
    private Action? _onDispose;

    public Subscription(Action onDispose) => _onDispose = onDispose;

    public void Detach() => _onDispose = null;

    public void Dispose()
    {
        var action = Interlocked.Exchange(ref _onDispose, null);
        action?.Invoke();
    }
}

/// <summary>
/// Strong handle to an entity owned by a <see cref="GpuiApp"/>.
/// </summary>
public readonly struct Entity<T> where T : class
{
    public EntityId Id { get; }
    private readonly GpuiApp _app;

    internal Entity(EntityId id, GpuiApp app)
    {
        Id = id;
        _app = app;
    }

    public T Read() => _app.ReadEntity<T>(Id);

    public TResult Read<TResult>(Func<T, TResult> reader) => reader(_app.ReadEntity<T>(Id));

    public void Update(Action<T, Context<T>> updater) => _app.UpdateEntity(Id, updater);

    public TResult Update<TResult>(Func<T, Context<T>, TResult> updater) => _app.UpdateEntity(Id, updater);

    public WeakEntity<T> Downgrade() => new(Id, new WeakReference<GpuiApp>(_app));
}

/// <summary>
/// Weak handle to an entity owned by a <see cref="GpuiApp"/>.
/// </summary>
public readonly struct WeakEntity<T> where T : class
{
    public EntityId Id { get; }
    private readonly WeakReference<GpuiApp> _app;

    internal WeakEntity(EntityId id, WeakReference<GpuiApp> app)
    {
        Id = id;
        _app = app;
    }

    public Entity<T>? Upgrade()
    {
        if (_app.TryGetTarget(out var app) && app.ContainsEntity(Id))
        {
            return new Entity<T>(Id, app);
        }
        return null;
    }
}

/// <summary>
/// Context passed to entity update callbacks, providing Notify, Emit, Observe, and Subscribe.
/// </summary>
public sealed class Context<T> where T : class
{
    private readonly GpuiApp _app;
    private readonly EntityId _entityId;

    internal Context(GpuiApp app, EntityId entityId)
    {
        _app = app;
        _entityId = entityId;
    }

    public EntityId EntityId => _entityId;

    public Entity<T> Entity() => new(_entityId, _app);

    public Entity<TOther> New<TOther>(Func<Context<TOther>, TOther> factory) where TOther : class =>
        _app.NewEntity(factory);

    public void Notify() => _app.NotifyEntity(_entityId);

    public void Emit<TEvent>(TEvent evt) => _app.EmitEvent(_entityId, evt);

    public Subscription Observe<TOther>(Entity<TOther> target, Action<TOther, Context<T>> onNotify)
        where TOther : class =>
        _app.AddObserver(target.Id, () =>
        {
            if (_app.ContainsEntity(_entityId) && _app.ContainsEntity(target.Id))
            {
                onNotify(target.Read(), this);
            }
        });

    public Subscription Subscribe<TOther, TEvent>(Entity<TOther> target, Action<TOther, TEvent, Context<T>> onEvent)
        where TOther : class =>
        _app.AddSubscriber<TEvent>(target.Id, evt =>
        {
            if (_app.ContainsEntity(_entityId) && _app.ContainsEntity(target.Id))
            {
                onEvent(target.Read(), evt, this);
            }
        });

    public Action<Action<T, Context<T>>> Listener(Action<T, Context<T>> action) =>
        _ => _app.UpdateEntity(_entityId, action);
}
