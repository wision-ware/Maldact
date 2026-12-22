using Maldact.CLI.Composition;
using Microsoft.Extensions.DependencyInjection;

namespace Maldact.CLI;

/// <summary>Entry point of the <c>maldact</c> command-line tool.</summary>
internal sealed class Program
{
    /// <summary>Runs the requested command.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>0 on success, otherwise an error code.</returns>
    public static async Task<int> Main(string[] args)
    {
        var services = new ServiceCollection().AddMaldactCli();

        return await CliApp.Create(services).RunAsync(args);
    }
}