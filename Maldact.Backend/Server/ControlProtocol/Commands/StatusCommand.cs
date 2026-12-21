using System.CommandLine;
using Maldact.Backend.Diagnostics;
using Maldact.Core.Server;

namespace Maldact.Backend.Server.ControlProtocol.Commands;

/// <summary>
/// The <c>status</c> command, which returns the server's metrics as JSON to any authenticated session.
/// </summary>
internal class StatusCommand : CommandWrapper
{
    /// <inheritdoc />
    public sealed override Command Command { get; protected set; }

    /// <summary>Creates the command.</summary>
    /// <param name="context">The session that the command acts on.</param>
    public StatusCommand(SessionContext context) : base(context)
    {
        Command = new Command("status", "Get server status info.");
        Command.SetAction(StatusHandler);
    }

    private async Task StatusHandler(ParseResult parseResult)
    {
        try
        {
            _ = Context.AccessPass ?? throw new UnauthorizedAccessException();

            var metrics = Context.GetServerDiagnosticMetrics()
                          ?? throw new InvalidDataException("No diagnostic data available.");
            
            await parseResult.Configuration.Output.WriteLineAsync(
                $" {Environment.NewLine}{DiagnosticMetricsSerializer.SerializeToString(metrics)}");
        }
        catch (UnauthorizedAccessException)
        {
            await parseResult.Configuration.Error.WriteLineAsync(UnauthorizedAccessMessage);
        }
        catch (InvalidDataException ex)
        {
            await parseResult.Configuration.Error.WriteLineAsync(ex.Message);
        }
    }
}