using FluentAssertions;
using Maldact.CLI.Commands.Status;
using Maldact.CLI.Common;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Core.Server.Authentication;
using Spectre.Console.Testing;

namespace Maldact.Tests.CliTests;

/// <summary>Checks that views print square brackets in dynamic values, which Spectre would otherwise read as markup.</summary>
public class ViewEscapingTests
{
    private const string Tricky = "[x] [/] [red]";

    private readonly TestConsole _out = new TestConsole().Width(300);
    private readonly TestConsole _error = new TestConsole().Width(300);
    private readonly Terminal _terminal;

    public ViewEscapingTests() => _terminal = new Terminal { Out = _out, Error = _error };

    [Theory]
    [InlineData(ConfigurationFileState.NotFound)]
    [InlineData(ConfigurationFileState.Invalid)]
    [InlineData(ConfigurationFileState.Valid)]
    public void ConfigurationFiles_ArePrintedLiterally(ConfigurationFileState state)
    {
        const string name = "[x][red].json";
        ConfigurationFileReport[] files = [new(ConfigurationKind.Model, name, state)];

        new ConfigView(_terminal).ShowFiles(files);
        _out.Output.Should().Contain(name);

        new ConfigView(_terminal).ShowPath("Label", name);
        _out.Output.Should().Contain($"Label target path: {name}");

        new StatusView(_terminal).Show(files, null, null);
        _out.Output.Should().Contain(state switch
        {
            ConfigurationFileState.NotFound => "FILE NOT FOUND",
            ConfigurationFileState.Invalid => $"CORRUPT ({name})",
            _ => $"OK ({name})"
        });
    }

    [Fact]
    public void Status_HostKeyAndErrorMessage_ArePrintedLiterally()
    {
        var connection = new ConnectionStateIndex { Host = "[::1]", Port = 5, AuthToken = new AuthToken("secret-key[ab]") };

        new StatusView(_terminal).Show(null, connection, new ServerProbe(true, Failure: ProbeFailure.Other, ErrorMessage: Tricky));

        _out.Output.Should().Contain("[::1]:5").And.Contain("***...ey[ab]").And.Contain("ONLINE").And.Contain($"FAULTED ({Tricky})");
    }

    [Fact]
    public async Task PathsAndHosts_ArePrintedLiterally()
    {
        new ConnectionView(_terminal).ShowConnecting(Tricky, 5);
        new StreamView(_terminal).ShowStarted($"file '{Tricky}'");
        new DatasetView(_terminal).ShowProcessed(Tricky);
        new ServerView(_terminal).ShowStatusSaved(Tricky);
        var training = new TrainingView(_terminal);
        training.ShowCompleted(Tricky);
        training.ShowMetricsSaved(Tricky);
        await training.ShowPreparationAsync(Tricky, progress =>
        {
            progress.Report(CLI.Commands.Model.PreparationStep.LoadingDataset);
            return Task.FromResult(0);
        });
        await training.ShowSavingAsync(Tricky, progress =>
        {
            progress.Report(CLI.Commands.Model.SavingStep.WritingArtifact);
            return Task.CompletedTask;
        });
        await new ServerView(_terminal).ShowStartingAsync("[x][red].zip", progress =>
        {
            progress.Report(CLI.Commands.Server.ServerStartStep.LoadingArtifact);
            return Task.FromResult(0);
        });

        _error.Output.Should().Contain($"connect to {Tricky}:5").And.Contain($"file '{Tricky}'")
            .And.Contain($"from {Tricky}...").And.Contain($"target: {Tricky}...").And.Contain("zip: [x][red].zip...");
        _out.Output.Should().Contain($"folder: {Tricky}").And.Contain($"exported successfully to: {Tricky}")
            .And.Contain($"saved successfully to: {Tricky}").And.Contain($"Metrics saved to: {Tricky}");
    }

    [Fact]
    public void Results_ArePrintedRawAndUnwrapped()
    {
        string payload = "[S1 ms - E2 ms | C1 ms] " + new string('x', 500) + "\n[/] [red]";

        new ResultsView(_terminal).ShowResults(payload);

        _out.Output.Should().Be(payload + Environment.NewLine);
        _error.Output.Should().BeEmpty();
    }
}
