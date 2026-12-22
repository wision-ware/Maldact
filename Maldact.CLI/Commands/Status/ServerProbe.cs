using Maldact.Backend.Diagnostics;

namespace Maldact.CLI.Commands.Status;

/// <summary>Why the server's metrics could not be read.</summary>
public enum ProbeFailure { None, Unauthorized, Unreachable, Other }

/// <summary>The result of contacting the server for the <c>status</c> command.</summary>
/// <param name="Authenticated">Whether the server accepted the access key.</param>
/// <param name="Metrics">The server's metrics, or <see langword="null"/> if they could not be read.</param>
/// <param name="Failure">Why they could not be read.</param>
/// <param name="ErrorMessage">The error, for <see cref="ProbeFailure.Other"/>.</param>
public sealed record ServerProbe(
    bool Authenticated,
    ServerDiagnosticMetrics? Metrics = null,
    ProbeFailure Failure = ProbeFailure.None,
    string? ErrorMessage = null);
