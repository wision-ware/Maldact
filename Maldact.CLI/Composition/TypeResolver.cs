using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace Maldact.CLI.Composition;

/// <summary>Lets Spectre.Console.Cli create commands from a service provider.</summary>
/// <param name="provider">The provider to use. Disposed together with the resolver.</param>
internal sealed class TypeResolver(ServiceProvider provider) : ITypeResolver, IDisposable
{
    /// <inheritdoc />
    public object? Resolve(Type? type) => type is null ? null : provider.GetService(type);

    /// <inheritdoc />
    public void Dispose() => provider.Dispose();
}
