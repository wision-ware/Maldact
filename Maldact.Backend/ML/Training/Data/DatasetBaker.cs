using System.Text.Json;
using Maldact.Backend.Preprocessing.Pipelines;
using Maldact.Common.Configuration.Extensions;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Backend.ML.Training.Data;

/// <summary>Preprocesses a raw dataset so that it can be used for training.</summary>
public sealed class DatasetBaker
{
    /// <summary>File name of a raw dataset's manifest.</summary>
    public const string DefaultManifestName = "dataset.json";
    /// <summary>File name of a preprocessed dataset's manifest.</summary>
    public const string BakedManifestName = "dataset.processed.json";
    private const double SampleRateToleranceHz = 1e-6;
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Runs every stream of a dataset through the preprocessing pipeline and writes the results with a new
    /// manifest.
    /// </summary>
    /// <param name="sourceDirectory">Directory with the raw dataset and its <c>dataset.json</c>.</param>
    /// <param name="targetDirectory">Directory to write to. Created if missing. Existing files are overwritten.</param>
    /// <param name="contract">
    /// The preprocessing to apply. Stored in the new manifest, with the normalization values that it leaves out.
    /// </param>
    /// <param name="maxDegreeOfParallelism">Maximum number of streams to process at once, or -1 for no limit.</param>
    /// <exception cref="ArgumentException">A directory is empty.</exception>
    /// <exception cref="FileNotFoundException">The manifest or one of its streams does not exist.</exception>
    /// <exception cref="InvalidOperationException">The contract has no input dimension.</exception>
    /// <exception cref="InvalidDataException">
    /// The manifest is invalid, or the contract resamples from a different rate than the dataset's, or a
    /// feature to normalize has no finite value in the training recordings.
    /// </exception>
    /// <remarks>
    /// If the pipeline resamples, the new manifest has the new sample rate, and its durations and events end with
    /// the last frame that was written. Normalization values that the contract leaves out are computed from the
    /// training recordings only.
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

        bool resamples = contract.ChangesSampleRate();
        if (resamples && Math.Abs(contract.InputSampleRate!.Value - manifest.GlobalSampleRateHz) > SampleRateToleranceHz)
        {
            throw new InvalidDataException(
                $"The preprocessing contract resamples from {contract.InputSampleRate} Hz, " +
                $"but the dataset was recorded at {manifest.GlobalSampleRateHz} Hz.");
        }

        contract = await NormalizationFitter.FitAsync(
            contract,
            manifest.TrainingStreams.Select(s => Path.Combine(sourceDirectory, s.FileName)).ToList(),
            maxDegreeOfParallelism);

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
        if (resamples)
        {
            StreamManifest Adjust(StreamManifest stream) =>
                AdjustToResampledFile(stream, sourceDirectory, targetDirectory, manifest.GlobalSampleRateHz, contract);

            stampedManifest = stampedManifest with
            {
                GlobalSampleRateHz = contract.GetSampleRate(),
                TrainingStreams = manifest.TrainingStreams.Select(Adjust).ToList(),
                CrossValidationStreams = manifest.CrossValidationStreams.Select(Adjust).ToList()
            };
        }

        string manifestTargetPath = Path.Combine(targetDirectory, BakedManifestName);

        string serializedManifest = JsonSerializer.Serialize(stampedManifest, DatasetJsonContext.Default.DatasetManifest);
        await File.WriteAllTextAsync(manifestTargetPath, serializedManifest);
    }

    /// <summary>Shortens a stream's duration and events by the time that resampling cut off at its end.</summary>
    /// <remarks>
    /// The resampler needs the next input frame to complete an output frame, so its output can be slightly shorter
    /// than its input. Without this, training would read past the end of the file.
    /// </remarks>
    private static StreamManifest AdjustToResampledFile(
        StreamManifest stream, string sourceDirectory, string targetDirectory, double sourceRateHz, PreprocessingContract contract)
    {
        double rawMs = GetFileDurationMs(
            Path.Combine(sourceDirectory, stream.FileName), contract.InputDimension!.Value, sourceRateHz);
        double resampledMs = GetFileDurationMs(
            Path.Combine(targetDirectory, stream.FileName), contract.FinalReshaping!.TargetDimension!.Value, contract.GetSampleRate());

        // subtract only the difference, so that a wrong duration in the raw manifest is still detected in training
        double durationMs = stream.DurationMs - Math.Max(0, rawMs - resampledMs);

        return stream with
        {
            DurationMs = durationMs,
            Events = stream.Events
                .Where(e => e.StartMs < durationMs)
                .Select(e => e with { EndMs = Math.Min(e.EndMs, durationMs) })
                .ToList()
        };
    }

    private static double GetFileDurationMs(string path, int featuresPerFrame, double sampleRateHz)
    {
        long frames = new FileInfo(path).Length / (featuresPerFrame * sizeof(float));
        return frames * 1000.0 / sampleRateHz;
    }
}
