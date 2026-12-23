using System.ComponentModel;
using Maldact.Backend.ML.Training.Data;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Spectre.Console.Cli;
using Maldact.Common.Configuration.JsonConfiguration;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.CLI.Commands.Dataset;

/// <summary>Arguments of <c>dataset process</c>.</summary>
public sealed class DatasetProcessSettings : GlobalCommandSettings
{
    /// <summary>Directory with the raw dataset and its <c>dataset.json</c>.</summary>
    [CommandArgument(0, "[datasetDirectory]")]
    [Description("Path to the directory containing raw data streams and the 'dataset.json' manifest.")]
    public string DatasetDirectory { get; init; } = string.Empty;

    /// <summary>Preprocessing contract to use instead of the registered one.</summary>
    [CommandOption("-c|--contract <contractPath>")]
    [Description("Optional path to an overriding PreprocessingContract JSON file. If omitted, uses the active global configuration index.")]
    public string? ContractPath { get; init; }

    /// <summary>Directory to write to. Defaults to <c>processed</c> in the dataset directory.</summary>
    [CommandOption("-o|--output <outputDirectory>")]
    [Description("Directory where the processed files will be saved. Defaults to a 'processed' folder inside the dataset directory.")]
    public string? OutputDirectory { get; init; }

    /// <summary>Maximum number of recordings to process at once. Defaults to the number of processors.</summary>
    [CommandOption("-p|--parallelism")]
    [Description("Maximum number of concurrent file streams to process simultaneously.")]
    public int MaxParallelism { get; init; } = Environment.ProcessorCount;
}

/// <summary>The <c>dataset process</c> command: preprocesses a raw dataset for training.</summary>
public sealed class DatasetProcessCommand(DatasetView view, IConfigurationIndexManager configurationIndexManager)
    : AsyncCommand<DatasetProcessSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, DatasetProcessSettings settings, CancellationToken ct)
    {
        string sourceDir = Path.GetFullPath(settings.DatasetDirectory);
        string targetDir = settings.OutputDirectory ?? Path.Combine(sourceDir, "processed");

        PreprocessingContract? contract = null;

        if (!string.IsNullOrWhiteSpace(settings.ContractPath))
        {
            if (!File.Exists(settings.ContractPath))
            {
                throw new CliException("File error", $"Specified preprocessing contract override file missing: {settings.ContractPath}");
            }
            
            contract = ConfigurationLoader.Load(() =>
                new JsonConfigurationProvider<PreprocessingContract>(settings.ContractPath).Config);
        }
        else
        {   
            contract = ConfigurationLoader.Load(() =>
                configurationIndexManager.GetPreprocessingContractProvider()?.Config);
        }

        if (contract == null)
        {
            throw new CliException("Error", "No processing parameters specified. Provide a local contract path using " +
                                            "--contract or run the configuration command to register a global contract state first.");
        }

        await view.ShowProcessingAsync(settings.MaxParallelism, () =>
            new DatasetBaker().ProcessDatasetAsync(sourceDir, targetDir, contract, settings.MaxParallelism));

        view.ShowProcessed(targetDir);

        return 0;
    }
}
