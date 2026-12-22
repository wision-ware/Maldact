using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace Maldact.CLI.Composition;

/// <summary>Lets Spectre.Console.Cli register its types in a service collection.</summary>
/// <param name="services">The collection to register in.</param>
internal sealed class TypeRegistrar(IServiceCollection services) : ITypeRegistrar
{
    /// <inheritdoc />
    public void Register(Type service, Type implementation) => services.AddSingleton(service, implementation);

    /// <inheritdoc />
    public void RegisterInstance(Type service, object implementation) => services.AddSingleton(service, implementation);

    /// <inheritdoc />
    public void RegisterLazy(Type service, Func<object> factory) => services.AddSingleton(service, _ => factory());

    /// <summary>Creates the resolver. Called once for every command that is run.</summary>
    public ITypeResolver Build() => new TypeResolver(services.BuildServiceProvider());
}
