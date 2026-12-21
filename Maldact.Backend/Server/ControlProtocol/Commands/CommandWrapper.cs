using System.CommandLine;
using System.CommandLine.Parsing;
using Maldact.Core.Server;

namespace Maldact.Backend.Server.ControlProtocol.Commands;

/// <summary>Base class for the commands of the control protocol.</summary>
/// <param name="context">The session that the command acts on.</param>
internal abstract class CommandWrapper(SessionContext context)
{
    /// <summary>The session that the command acts on.</summary>
    protected readonly SessionContext Context = context;
    
    /// <summary>The command to register with the parser.</summary>
    public abstract Command Command { get; protected set; }
    
    /// <summary>Error message for sessions that lack the required access.</summary>
    protected const string UnauthorizedAccessMessage =  "Unauthorized command execution!";
}