using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace Tagium.Cli;

/// <summary>
/// Adapts the host's <see cref="IServiceCollection"/> to Spectre.Console.Cli's resolver.
/// Commands and their constructor dependencies are resolved from the built provider,
/// so registering a command's dependencies once is all it takes for it to work.
/// </summary>
public sealed class TypeRegistrar : ITypeRegistrar, ITypeResolver
{
    private readonly IServiceCollection _services;

    public TypeRegistrar(IServiceCollection services)
    {
        _services = services;
    }

    /// <summary>The provider built by <see cref="Build"/>; null until then. Kept so the host can dispose it.</summary>
    public ServiceProvider? Provider { get; private set; }

    public ITypeResolver Build()
    {
        Provider ??= _services.BuildServiceProvider();
        return this;
    }

    public void Register(Type service, Type implementation)
    {
        _services.AddTransient(service, implementation);
    }

    public void RegisterInstance(Type service, object implementation)
    {
        _services.AddSingleton(service, implementation);
    }

    public void RegisterLazy(Type service, Func<object> factory)
    {
        _services.AddTransient(service, _ => factory());
    }

    public object? Resolve(Type? type)
    {
        return type is null ? null : Provider?.GetService(type);
    }
}
