using System.ComponentModel;
using Spectre.Console.Cli;

namespace Maldact.CLI.Common;

/// <summary>Shared options of the commands that connect to a server.</summary>
/// <remarks>The options replace the saved connection as a whole. The two are never combined.</remarks>
public abstract class ConnectionSettings : GlobalCommandSettings
{
    /// <summary>Host name or IP address of the server to use instead of the saved connection.</summary>
    [CommandOption("--host <host>")]
    [Description("Server to use instead of the saved connection. Requires --key.")]
    public string? Host { get; init; }

    /// <summary>The server's control port. Defaults to 5000.</summary>
    [CommandOption("--port <port>")]
    [Description("Control port of the server given by --host. Defaults to 5000.")]
    public int? Port { get; init; }

    /// <summary>The access key for <see cref="Host"/>.</summary>
    [CommandOption("--key <accessKey>")]
    [Description("Access key for the server given by --host.")]
    public string? AccessKey { get; init; }
}
