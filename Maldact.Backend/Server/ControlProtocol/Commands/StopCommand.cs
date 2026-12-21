using System.CommandLine;
using Maldact.Core.Server;
using Maldact.Core.Server.Authentication;

namespace Maldact.Backend.Server.ControlProtocol.Commands;

/// <summary>The <c>stop</c> command, which shuts the server down. Requires admin access.</summary>
internal class StopCommand : CommandWrapper
{
    /// <inheritdoc />
    public sealed override Command Command { get; protected set; }

    /// <summary>Creates the command.</summary>
    /// <param name="context">The session that the command acts on.</param>
    public StopCommand(SessionContext context) : base(context)
    {
        Command = new Command("stop", "Terminate the server runtime gracefully.");
        Command.SetAction(StopHandler);
    }

    private async Task StopHandler(ParseResult parseResult)
    {
        try
        {
            _ = Context.AccessPass ?? throw new UnauthorizedAccessException();
            
            Context.RequestServerShutdown();
            await parseResult.Configuration.Output.WriteLineAsync("Server shutdown requested.");
        }
        catch (UnauthorizedAccessException)
        {
            // also thrown for authenticated sessions without admin access
            await parseResult.Configuration.Error.WriteLineAsync(UnauthorizedAccessMessage);
        }
    }
}