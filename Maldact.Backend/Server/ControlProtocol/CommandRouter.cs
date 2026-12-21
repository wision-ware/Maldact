using System.CommandLine;
using System.Runtime.CompilerServices;
using System.Text;
using Maldact.Backend.Server.ControlProtocol.Commands;
using Maldact.Backend.Server.ControlProtocol.Responses;
using Maldact.Backend.Server.ControlProtocol.Utils;
using Maldact.Core.Server;

namespace Maldact.Backend.Server.ControlProtocol;

/// <summary>Parses and runs the text commands that clients send.</summary>
internal class CommandRouter
{
    /// <summary>The command parser of a session and a lock that lets only one command run at a time.</summary>
    private record SessionRouterState(
        CommandLineConfiguration CommandParser,
        SemaphoreSlim ExecutionLock);

    // entries disappear together with their session
    private readonly ConditionalWeakTable<SessionContext, SessionRouterState> _sessionStates = new();

    /// <summary>Creates the parser with all commands bound to a session.</summary>
    /// <param name="context">The session that the commands act on.</param>
    private static CommandLineConfiguration GetCommandLineConfiguration(SessionContext context)
    {
        var rootCommand = new RootCommand("Maldact Control Protocol")
        {
            new ResultsCommands(context).Command,
            new StatusCommand(context).Command,
            new StopCommand(context).Command,
            new AuthenticateCommand(context).Command,
            new StreamCommand(context).Command
        };
        
        return new CommandLineConfiguration(rootCommand);
    }
    
    /// <summary>Runs one command.</summary>
    /// <param name="input">The command line, without the line break.</param>
    /// <param name="context">The session that sent the command.</param>
    /// <returns>The command's output. Unhandled exceptions are returned as error responses.</returns>
    public async Task<CommandResponse> ExecuteAsync(string input, SessionContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        var state = _sessionStates.GetValue(context, ctx => 
            new SessionRouterState(GetCommandLineConfiguration(ctx), new SemaphoreSlim(1, 1)));

        var outputCapture = new CommandResultCapture();
        var outputErrCapture = new CommandResultCapture { ResultType = CommandResponse.Type.Error };

        await state.ExecutionLock.WaitAsync();
        try
        {
            state.CommandParser.Output = outputCapture;
            state.CommandParser.Error = outputErrCapture;

            var exitCode = await state.CommandParser.InvokeAsync(input);
            
            return exitCode != 0 
                ? outputErrCapture.GetCommandResponse() 
                : outputCapture.GetCommandResponse();
        }
        catch (Exception ex)
        {
            return new CommandResponse(CommandResponse.Type.Error, ex.Message, ex.StackTrace);
        }
        finally
        {
            state.ExecutionLock.Release();
        }
    }
}