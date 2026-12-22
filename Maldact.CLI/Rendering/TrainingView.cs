using Maldact.CLI.Commands.Model;
using Maldact.CLI.Common;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.ML.Training;
using Spectre.Console;

namespace Maldact.CLI.Rendering;

/// <summary>Output of the <c>model train</c> command.</summary>
public sealed class TrainingView(ITerminal terminal)
{
    /// <summary>Shows a heading.</summary>
    public void ShowHeader() =>
        terminal.Error.Write(new Rule("[grey]Maldact Model Pipeline[/]").LeftJustified());

    /// <summary>Shows a spinner while configurations and data are loaded.</summary>
    /// <param name="datasetDirectory">The dataset being loaded.</param>
    /// <param name="work">Loads them and reports its steps.</param>
    /// <returns>The result of <paramref name="work"/>.</returns>
    public Task<T> ShowPreparationAsync<T>(string datasetDirectory, Func<IProgress<PreparationStep>, Task<T>> work) =>
        terminal.Error.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(Style.Parse("green"))
            .StartAsync("Initializing pipeline configurations...", ctx =>
                work(new SynchronousProgress<PreparationStep>(step => ctx.Status(step switch
                {
                    PreparationStep.LoadingDataset =>
                        $"Loading dataset manifest from [white]{Markup.Escape(datasetDirectory)}[/]...",
                    PreparationStep.CreatingDataLoader => "Setting up data loader...",
                    _ => throw new ArgumentOutOfRangeException(nameof(step))
                }))));

    /// <summary>Shows that everything is loaded and training starts.</summary>
    public void ShowPrepared()
    {
        terminal.Out.MarkupLine("[bold green]✔[/] Core training pipeline workspace initialized.");
        terminal.Error.MarkupLine("\n[grey]Starting Model Optimization...[/]");
    }

    /// <summary>Shows a progress bar while the model is trained.</summary>
    /// <param name="maxEpochs">Maximum number of epochs.</param>
    /// <param name="work">Trains the model and reports each epoch.</param>
    /// <returns>The result of <paramref name="work"/>.</returns>
    public Task<T> ShowTrainingAsync<T>(int maxEpochs, Func<IProgress<EpochMetrics>, Task<T>> work) =>
        CreateProgress().StartAsync(async ctx =>
        {
            var progressTask = ctx.AddTask("[green]Allocating engine execution context...[/]", maxValue: maxEpochs);

            var result = await work(new SynchronousProgress<EpochMetrics>(metrics =>
            {
                progressTask.Value = metrics.Epoch;
                progressTask.Description = 
                    $"[green]Training[/] | " +
                    $"Epoch: [bold]{metrics.Epoch}/{metrics.MaxEpochs}[/] | " +
                    $"TrainLoss: [white]{metrics.TrainLoss:F4}[/] | " +
                    $"ValLoss: [white]{metrics.ValLoss:F4}[/] | " +
                    $"Patience: {metrics.PatienceElapsed}/{metrics.MaxPatience}";
            }));

            progressTask.Description = "[bold green]✔ Model parameters converged[/]";
            progressTask.StopTask();
            return result;
        });

    /// <summary>Shows a progress bar while a consolidator is tuned.</summary>
    /// <param name="maxCycles">Maximum number of candidates to try.</param>
    /// <param name="work">Tunes the consolidator and reports each candidate.</param>
    /// <returns>The result of <paramref name="work"/>.</returns>
    public Task<ConsolidatorConfiguration> ShowTuningAsync(
        int maxCycles, Func<IProgress<TuningMetrics>, Task<ConsolidatorConfiguration>> work) =>
        CreateProgress().StartAsync(async ctx =>
        {
            var tuneTask = ctx.AddTask("[green]Preparing tuning loop...[/]", maxValue: maxCycles);

            var result = await work(new SynchronousProgress<TuningMetrics>(metrics =>
            {
                tuneTask.Value = metrics.CurrentIteration;
                tuneTask.Description = 
                    $"[green]Tuning[/] | " +
                    $"Step: [white]{metrics.CurrentIteration}/{metrics.MaxIterations}[/] | " +
                    $"Latest F1: [white]{metrics.LatestScore:P2}[/] | " +
                    $"Best: [white]{Markup.Escape($"{metrics.BestAlgorithm}")}[/] ({metrics.BestScore:P2})";
            }));

            tuneTask.Description = $"[bold green]✔ Tuning phase complete. Algorithm: {result.GetType().Name.Replace("Configuration", "")}[/]";
            tuneTask.StopTask();
            return result;
        });

    /// <summary>Shows a spinner while the deployment artifact is written.</summary>
    /// <param name="outputPath">Path of the artifact.</param>
    /// <param name="work">Writes the artifact and reports when it starts writing the file.</param>
    public Task ShowSavingAsync(string outputPath, Func<IProgress<SavingStep>, Task> work) =>
        terminal.Error.Status()
            .Spinner(Spinner.Known.BouncingBar)
            .SpinnerStyle(Style.Parse("blue"))
            .StartAsync("Assembling compressed deployment artifact...", ctx =>
                work(new SynchronousProgress<SavingStep>(_ =>
                    ctx.Status($"Writing deployment archive to target: [yellow]{Markup.Escape(outputPath)}[/]..."))));

    /// <summary>Shows where the deployment artifact was saved.</summary>
    /// <param name="outputPath">Path of the artifact.</param>
    public void ShowCompleted(string outputPath) =>
        terminal.Out.MarkupLine($"\n[bold green]✔ Training Sequence Finalized![/] Deployment artifact saved successfully to: [white]{Markup.Escape(outputPath)}[/]");

    /// <summary>Shows where the metrics were saved.</summary>
    /// <param name="path">Path of the metrics file.</param>
    public void ShowMetricsSaved(string path) =>
        terminal.Out.MarkupLine($"[grey]Metrics saved to: {Markup.Escape(path)}[/]");

    private Progress CreateProgress() =>
        terminal.Error.Progress()
            .AutoClear(false)
            .Columns(
                new TaskDescriptionColumn { Alignment = Justify.Left },
                new ProgressBarColumn(),
                new PercentageColumn(),
                new ElapsedTimeColumn(),
                new SpinnerColumn()
            );
}
