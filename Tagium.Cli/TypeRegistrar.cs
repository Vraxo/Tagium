using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace Tagium.Cli;

public sealed class TypeRegistrar : ITypeRegistrar, ITypeResolver
{
    private readonly IServiceCollection _services;

    public TypeRegistrar(IServiceCollection services)
    {
        _services = services;
    }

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
