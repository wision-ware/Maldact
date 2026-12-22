using Maldact.Backend.Preprocessing.Pipelines;
using Maldact.Common.Configuration.Extensions;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Backend.ML.Training.Data;

/// <summary>Computes the bounds and statistics that a contract's normalization steps leave out.</summary>
/// <remarks>
/// The values become part of the contract, so training and the server scale data in the same way.
/// </remarks>
public static class NormalizationFitter
{
    /// <summary>Computes the missing values of each normalization step from whole recordings.</summary>
    /// <param name="contract">The contract to complete.</param>
    /// <param name="recordingPaths">
    /// The raw recordings. Use only training recordings, so that validation stays independent.
    /// </param>
    /// <param name="maxDegreeOfParallelism">Maximum number of recordings to read at once, or -1 for no limit.</param>
    /// <returns>
    /// The contract with one value per feature for everything that was missing. Values that were set are kept.
    /// </returns>
    /// <exception cref="ArgumentException">The contract or one of its steps lacks a required value.</exception>
    /// <exception cref="InvalidDataException">
    /// A feature has no finite value in any recording when it reaches the normalization step.
    /// </exception>
    /// <remarks>
    /// Each step is fitted to the output of the steps before it, which takes one pass over the recordings. NaN and
    /// infinite values are ignored.
    /// </remarks>
    public static async Task<PreprocessingContract> FitAsync(
        PreprocessingContract contract, IReadOnlyList<string> recordingPaths, int maxDegreeOfParallelism)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(recordingPaths);

        for (int i = 0; i < contract.Pipeline.Count; i++)
        {
            var step = contract.Pipeline[i];
            if (step.Type != PreprocessingStep.PreprocessingStepType.Normalization
                || step.Normalization is not { } options || !options.NeedsStatistics()) continue;

            FeatureStatistics[] statistics = await MeasureAsync(contract, i, recordingPaths, maxDegreeOfParallelism);
            
            int emptyFeature = Array.FindIndex(statistics, s => s.Count == 0);
            if (emptyFeature >= 0)
            {
                throw new InvalidDataException(
                    $"Cannot normalize feature {emptyFeature} in pipeline step {i + 1}, " +
                    "because the training recordings contain no finite value for it.");
            }

            var fittedPipeline = contract.Pipeline.ToList();
            fittedPipeline[i] = step with { Normalization = Complete(options, statistics) };
            contract = contract with { Pipeline = fittedPipeline };
        }

        return contract;
    }

    private static NormalizationOptions Complete(NormalizationOptions options, FeatureStatistics[] statistics)
    {
        float[]? Fit(float[]? featureValues, float? sharedValue, Func<FeatureStatistics, double> select) =>
            featureValues ?? (sharedValue is null ? statistics.Select(s => (float)select(s)).ToArray() : null);

        return options.Method switch
        {
            NormalizationOptions.NormalizationMethod.MinMax => options with
            {
                FeatureMins = Fit(options.FeatureMins, options.MinBound, s => s.Min),
                FeatureMaxes = Fit(options.FeatureMaxes, options.MaxBound, s => s.Max)
            },
            NormalizationOptions.NormalizationMethod.ZScore => options with
            {
                FeatureMeans = Fit(options.FeatureMeans, options.Mean, s => s.Mean),
                FeatureStdDevs = Fit(options.FeatureStdDevs, options.StdDev, s => s.StdDev)
            },
            _ => throw new ArgumentOutOfRangeException(nameof(options))
        };
    }

    /// <summary>Measures the data that reaches a step of the pipeline.</summary>
    private static async Task<FeatureStatistics[]> MeasureAsync(
        PreprocessingContract contract, int stepIndex, IReadOnlyList<string> recordingPaths, int maxDegreeOfParallelism)
    {
        int dimension = contract.BuildSteps(stepIndex).OutputDimension;
        var perRecording = new FeatureStatistics[recordingPaths.Count][];

        var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism };
        await Parallel.ForAsync(0, recordingPaths.Count, parallelOptions, async (recording, _) =>
        {
            var statistics = new FeatureStatistics[dimension];
            var steps = contract.BuildSteps(stepIndex).Steps;

            await using var reader = StreamBaker.OpenRecording(recordingPaths[recording]);
            await StreamBaker.ReadChunksAsync(reader, contract.InputDimension!.Value, chunk =>
            {
                foreach (var step in steps) step.Process(chunk);

                ReadOnlySpan<float> values = chunk.CurrentData;
                for (int v = 0; v < values.Length; v++) statistics[v % dimension].Add(values[v]);
            });
            
            perRecording[recording] = statistics;
        });

        // merge in a fixed order, so that the result does not depend on which recording finished first
        var total = new FeatureStatistics[dimension];
        foreach (var statistics in perRecording)
        {
            for (int f = 0; f < dimension; f++) total[f].Merge(statistics[f]);
        }
        return total;
    }

    /// <summary>Running statistics of one feature, updated with Welford's algorithm.</summary>
    private struct FeatureStatistics
    {
        private double _sumOfSquaredDeviations;

        public long Count { get; private set; }
        public double Mean { get; private set; }
        public float Min { get; private set; }
        public float Max { get; private set; }

        public readonly double StdDev => Math.Sqrt(_sumOfSquaredDeviations / Count);

        public void Add(float value)
        {
            if (!float.IsFinite(value)) return;

            Min = Count == 0 ? value : Math.Min(Min, value);
            Max = Count == 0 ? value : Math.Max(Max, value);
            Count++;
            double deviation = value - Mean;
            Mean += deviation / Count;
            _sumOfSquaredDeviations += deviation * (value - Mean);
        }

        public void Merge(FeatureStatistics other)
        {
            if (other.Count == 0) return;
            if (Count == 0)
            {
                this = other;
                return;
            }

            long count = Count + other.Count;
            double difference = other.Mean - Mean;
            _sumOfSquaredDeviations += other._sumOfSquaredDeviations
                                       + difference * difference * ((double)Count * other.Count / count);
            Mean += difference * other.Count / count;
            Min = Math.Min(Min, other.Min);
            Max = Math.Max(Max, other.Max);
            Count = count;
        }
    }
}
