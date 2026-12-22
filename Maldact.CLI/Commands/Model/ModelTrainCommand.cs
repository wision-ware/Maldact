using System.Text.Json;
using Spectre.Console.Cli;
using Maldact.Backend.ML.Builders;
using Maldact.Backend.ML.Consolidation.Tuning;
using Maldact.Backend.ML.Packaging;
using Maldact.Backend.ML.Training.Data;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Common.Configuration.Extensions;
using Maldact.Common.Configuration.JsonConfiguration;
using Maldact.Core.Config;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.ML.Training;

namespace Maldact.CLI.Commands.Model;

/// <summary>Arguments of <c>model train</c>.</summary>
public sealed class ModelTrainSettings : GlobalCommandSettings
{
    /// <summary>Directory with a preprocessed dataset.</summary>
    [CommandArgument(0, "[datasetDir]")]
    public string Dataset { get; init; } = string.Empty;

    /// <summary>Path of the deployment artifact to write.</summary>
    [CommandArgument(1, "[modelZip]")]
    public string Output { get; init; } = string.Empty;
    
    /// <summary>Training configuration to use instead of the registered one.</summary>
    [CommandOption("--train-config")]
    public string? TrainingConfigurationPath { get; init; }
    
    /// <summary>Model specification to use instead of the registered one.</summary>
    [CommandOption("--model-spec")]
    public string? ModelSpecificationPath { get; init; }
    
    /// <summary>File to write training and tuning metrics to, as JSON.</summary>
    [CommandOption("--metrics-log")]
    public string? MetricsLogPath { get; init; }
}

/// <summary>
/// The <c>model train</c> command: trains a model, tunes a consolidator for it, and saves both as a deployment
/// artifact.
/// </summary>
public sealed class ModelTrainCommand(TrainingView view, IConfigurationIndexManager configurationIndexManager)
    : AsyncCommand<ModelTrainSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, ModelTrainSettings settings, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(settings.Dataset))
        {
            throw new CliException("Argument error", "Dataset directory path not provided.");
        }
        if (string.IsNullOrEmpty(settings.Output))
        {
            throw new CliException("Argument error", "Output zip path not provided.");
        }
        
        view.ShowHeader();

        PipelineState data;
        try
        {
            data = await view.ShowPreparationAsync(settings.Dataset, progress => PrepareAsync(settings, progress));
        }
        catch (Exception e)
        {
            throw new CliException("Configuration Error", e.Message);
        }

        var metricsPayload = new MetricsExportPayload();

        view.ShowPrepared();
        
        var trainingLoop = data.TrainingConfiguration.BuildLoop(data.ModelSpecification);

        var modelParams = await view.ShowTrainingAsync(
            data.TrainingConfiguration.MaxEpochs ?? int.MaxValue,
            progress => trainingLoop.RunAsync(data.FormattedLoader, new SynchronousProgress<EpochMetrics>(metrics =>
            {
                metricsPayload.TrainingMetrics.Add(metrics);
                progress.Report(metrics);
            })));
        
        if (modelParams == null) throw new InvalidDataException("Training process unexpectedly yielded no parameters.");
        
        var rawInference = modelParams.GetRawInference(data.ModelSpecification);
        double frameRate = data.ModelSpecification.GetFrameRate(data.RawLoader.SampleRateHz);
        var consolidatorOptimizer = data.TrainingConfiguration.GetOptimizer(frameRate, data.RawLoader.Classes);
        var tuningLoop = new ConsolidatorTuningLoop(rawInference, data.TrainingConfiguration.MaxTuningCycles);
        
        var consolidatorConfiguration = await view.ShowTuningAsync(
            data.TrainingConfiguration.MaxTuningCycles,
            progress => tuningLoop.RunAsync(data.RawLoader, consolidatorOptimizer, new SynchronousProgress<TuningMetrics>(metrics =>
            {
                metricsPayload.TuningMetrics.Add(metrics);
                progress.Report(metrics);
            })));

        await view.ShowSavingAsync(settings.Output, async progress =>
        {
            var deploymentArtifact = new DeploymentArtifact
            {
                ConsolidatorConfiguration = consolidatorConfiguration,
                Parameters = modelParams,
                Contract = data.RawLoader.Preprocessing ?? throw new InvalidOperationException("The pipeline environment lacks a valid preprocessing data contract reference."),
                Specification = data.ModelSpecification
            };
            
            progress.Report(SavingStep.WritingArtifact);
            await ArtifactManager.CreateDeploymentZipAsync(deploymentArtifact, settings.Output);
        });

        view.ShowCompleted(settings.Output);
        
        if (!string.IsNullOrWhiteSpace(settings.MetricsLogPath))
        {
            var jsonOptions = new JsonSerializerOptions 
            { 
                WriteIndented = true, 
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } 
            };
            string jsonOutput = JsonSerializer.Serialize(metricsPayload, jsonOptions);
            await File.WriteAllTextAsync(settings.MetricsLogPath, jsonOutput, ct);
            view.ShowMetricsSaved(settings.MetricsLogPath);
        }
        return 0;
    }

    /// <summary>Loads the configurations and the dataset.</summary>
    private async Task<PipelineState> PrepareAsync(ModelTrainSettings settings, IProgress<PreparationStep> progress)
    {
        var trainingConfigProvider = settings.TrainingConfigurationPath is null
            ? configurationIndexManager.GetTrainingConfigurationProvider() ??
              throw new InvalidDataException(
                  "Active Training Configuration is missing from index registry.")
            : new JsonConfigurationProvider<TrainingConfiguration>(settings.TrainingConfigurationPath);

        var modelSpecificationProvider = settings.ModelSpecificationPath is null
            ? configurationIndexManager.GetModelSpecificationProvider() ??
              throw new InvalidDataException(
                  "Active Model Specification is missing from index registry.")
            : new JsonConfigurationProvider<ModelSpecification>(settings.ModelSpecificationPath);
        
        var trainingConfiguration = trainingConfigProvider.Config;
        var modelSpecification = modelSpecificationProvider.Config;
        var seed = trainingConfiguration.RandomSeed;

        progress.Report(PreparationStep.LoadingDataset);
        var rawLoader = await ManifestDataset.LoadAsync(settings.Dataset, seed);

        progress.Report(PreparationStep.CreatingDataLoader);
        var formattedLoader = rawLoader.AddFormatting(modelSpecification, trainingConfiguration, seed);

        return new PipelineState(rawLoader, formattedLoader, trainingConfiguration, modelSpecification);
    }
    
    private sealed record PipelineState(
        ManifestDataset RawLoader,
        IFormattedLabeledTrainingDataLoader FormattedLoader,
        TrainingConfiguration TrainingConfiguration,
        ModelSpecification ModelSpecification);
    
    private sealed record MetricsExportPayload
    {
        public List<EpochMetrics> TrainingMetrics { get; } = new();
        public List<TuningMetrics> TuningMetrics { get; } = new();
    }
}
