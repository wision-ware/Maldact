using System.CommandLine;
using System.Linq.Expressions;
using Maldact.Core.Server;
using Maldact.Core.Server.Authentication;

namespace Maldact.Backend.Server.ControlProtocol.Commands;

/// <summary>The <c>authenticate</c> command, which logs a session in with an access key.</summary>
internal class AuthenticateCommand : CommandWrapper
{
    /// <inheritdoc />
    public sealed override Command Command { get; protected set; }
    
    /// <summary>Creates the command.</summary>
    /// <param name="context">The session that the command acts on.</param>
    public AuthenticateCommand(SessionContext context) : base(context)
    {
        Command = new Command("authenticate", "Authenticate for regular or admin access.")
        {
            new Argument<string>("auth-token")
            {
                Description = "The identity token to authenticate with."
            }
        };
        Command.SetAction(AuthenticateHandler);
    }

    private async Task AuthenticateHandler(ParseResult parseResult)
    {
        var tokenValue = parseResult.GetValue<string>("auth-token");
        
        if (string.IsNullOrWhiteSpace(tokenValue))
        {
            await parseResult.Configuration.Error.WriteLineAsync("No auth token provided.");
            return;
        }
        
        var token = new AuthToken(tokenValue);
        
        if (Context.Authenticator.Authenticate(token, out var pass) && pass != null)
        {
            Context.SetAuthenticatedState(pass);
            
            await parseResult.Configuration.Output.WriteLineAsync();
        }
        else
        {
            await parseResult.Configuration.Error.WriteLineAsync("Authentication failed: Invalid or unauthorized token.");
        }
    }
}