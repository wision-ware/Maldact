using System.Text.Json;
using Maldact.Backend.Preprocessing.Pipelines;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Backend.ML.Training.Data;

/// <summary>Preprocesses a raw dataset so that it can be used for training.</summary>
public sealed class DatasetBaker
{
    /// <summary>File name of a raw dataset's manifest.</summary>
    public const string DefaultManifestName = "dataset.json";
    /// <summary>File name of a preprocessed dataset's manifest.</summary>
    public const string BakedManifestName = "dataset.processed.json";
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Runs every stream of a dataset through the preprocessing pipeline and writes the results with a new
    /// manifest.
    /// </summary>
    /// <param name="sourceDirectory">Directory with the raw dataset and its <c>dataset.json</c>.</param>
    /// <param name="targetDirectory">Directory to write to. Created if missing. Existing files are overwritten.</param>
    /// <param name="contract">The preprocessing to apply. Stored in the new manifest.</param>
    /// <param name="maxDegreeOfParallelism">Maximum number of streams to process at once, or -1 for no limit.</param>
    /// <exception cref="ArgumentException">A directory is empty.</exception>
    /// <exception cref="FileNotFoundException">The manifest or one of its streams does not exist.</exception>
    /// <exception cref="InvalidOperationException">The contract has no input dimension.</exception>
    /// <exception cref="InvalidDataException">The manifest is invalid.</exception>
    /// <remarks>
    /// The new manifest keeps the original sample rate and durations, even if the pipeline resamples.
    /// </remarks>
    public async Task ProcessDatasetAsync(
        string sourceDirectory, 
        string targetDirectory, 
        PreprocessingContract contract, 
        int maxDegreeOfParallelism)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (string.IsNullOrWhiteSpace(sourceDirectory)) throw new ArgumentException("Source directory path is required.", nameof(sourceDirectory));
        if (string.IsNullOrWhiteSpace(targetDirectory)) throw new ArgumentException("Target directory path is required.", nameof(targetDirectory));
        if (contract.InputDimension == null) throw new InvalidOperationException("The configuration contract must specify an InputDimension.");

        string manifestSourcePath = Path.Combine(sourceDirectory, DefaultManifestName);
        if (!File.Exists(manifestSourcePath))
        {
            throw new FileNotFoundException($"Failed to locate the base dataset manifest layout: {manifestSourcePath}");
        }

        string rawJson = await File.ReadAllTextAsync(manifestSourcePath);
        var manifest = JsonSerializer.Deserialize(rawJson, DatasetJsonContext.Default.DatasetManifest) 
            ?? throw new InvalidDataException($"Dataset manifest at '{manifestSourcePath}' resolved to an invalid null state.");
        
        manifest.Validate(sourceDirectory);

        Directory.CreateDirectory(targetDirectory);

        var allStreams = new List<StreamManifest>();
        allStreams.AddRange(manifest.TrainingStreams);
        allStreams.AddRange(manifest.CrossValidationStreams);

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism,
            CancellationToken = CancellationToken.None
        };

        var baker = new StreamBaker(() => (contract.BuildPipeline(), (float)manifest.GlobalSampleRateHz));

        await Parallel.ForEachAsync(allStreams, parallelOptions, async (stream, cancellationToken) =>
        {
            string rawPath = Path.Combine(sourceDirectory, stream.FileName);
            string bakedPath = Path.Combine(targetDirectory, stream.FileName);

            string? subDir = Path.GetDirectoryName(bakedPath);
            if (subDir != null)
            {
                Directory.CreateDirectory(subDir);
            }

            await baker.BakeStreamAsync(rawPath, bakedPath, contract.InputDimension.Value);
        });

        var stampedManifest = manifest with { Preprocessing = contract };
        string manifestTargetPath = Path.Combine(targetDirectory, BakedManifestName);

        string serializedManifest = JsonSerializer.Serialize(stampedManifest, DatasetJsonContext.Default.DatasetManifest);
        await File.WriteAllTextAsync(manifestTargetPath, serializedManifest);
    }
}