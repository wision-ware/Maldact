using Maldact.Backend.Preprocessing.DSPs;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Preprocessing.Pipelines;

/// <summary>Creates preprocessing pipelines from their configuration.</summary>
public static class PreprocessingContractPipelineBuilderExtensions
{
    /// <summary>Creates the pipeline that a contract describes, ending with the contract's final reshaping.</summary>
    /// <param name="contract">The contract to build. Pipelines are stateful, so each stream needs its own.</param>
    /// <exception cref="ArgumentException">
    /// The contract or one of its steps lacks a required value, such as the statistics of a normalization step.
    /// </exception>
    /// <exception cref="InvalidOperationException">A step has an unknown type.</exception>
    public static IDataPreprocessor BuildPipeline(this PreprocessingContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);

        var (preprocessors, outputDimension, outputSampleRate) = contract.BuildSteps(contract.Pipeline.Count);
        
        var finalStep = new PreprocessingStep
        {
            Type = PreprocessingStep.PreprocessingStepType.Reshaping,
            Reshaping = contract.FinalReshaping,
        };
        
        (IDataPreprocessor finalReshaper, _) = finalStep.CreateFilter(outputDimension, outputSampleRate);
        preprocessors.Add(finalReshaper);
        
        return new LinearPipelineCompositePreprocessor(preprocessors);
    }

    /// <summary>Creates the first steps of a contract's pipeline, without the final reshaping.</summary>
    /// <param name="contract">The contract that contains the steps.</param>
    /// <param name="stepCount">Number of steps to create.</param>
    /// <returns>The steps, and the dimension and sample rate of the data after them.</returns>
    /// <exception cref="ArgumentException">The contract or one of the steps lacks a required value.</exception>
    /// <exception cref="InvalidOperationException">A step has an unknown type.</exception>
    public static (List<IDataPreprocessor> Steps, int OutputDimension, double OutputSampleRate) BuildSteps(
        this PreprocessingContract contract, int stepCount)
    {
        ArgumentNullException.ThrowIfNull(contract);

        var preprocessors = new List<IDataPreprocessor>();
        var currentSampleRate = contract.InputSampleRate ?? throw new ArgumentException("InputSampleRate missing.");
        var currentDimension = contract.InputDimension ?? throw new ArgumentException("InputDimension missing.");

        foreach (var prepStep in contract.Pipeline.Take(stepCount))
        {
            (IDataPreprocessor preprocessor, double resampleRate) 
                = prepStep.CreateFilter(currentDimension, currentSampleRate);
            
            preprocessors.Add(preprocessor);

            currentDimension = preprocessor.OutputDimension;
            currentSampleRate = resampleRate;
        }

        return (preprocessors, currentDimension, currentSampleRate);
    }

    /// <summary>Creates a single preprocessing step.</summary>
    /// <param name="step">The step's configuration. The options that match its type must be set.</param>
    /// <param name="inputDimension">Number of features per timestep in the step's input.</param>
    /// <param name="inputSampleRate">Sample rate of the step's input, in Hz.</param>
    /// <returns>The step and the sample rate of its output, in Hz.</returns>
    /// <exception cref="ArgumentException">The step lacks its options or a required value.</exception>
    /// <exception cref="InvalidOperationException">The step has an unknown type.</exception>
    public static (IDataPreprocessor Dsp, double OutputSampleRate) CreateFilter(
        this PreprocessingStep step, int inputDimension, double inputSampleRate)
    {
        return step.Type switch
        {
            PreprocessingStep.PreprocessingStepType.Imputation => BuildImputation(step.Imputation, inputDimension, inputSampleRate),
            PreprocessingStep.PreprocessingStepType.Smoothing => BuildSmoothing(step.Smoothing, inputDimension, inputSampleRate),
            PreprocessingStep.PreprocessingStepType.Resampling => BuildResampling(step.Resampling, inputDimension, inputSampleRate),
            PreprocessingStep.PreprocessingStepType.Reshaping => BuildReshaping(step.Reshaping, inputDimension, inputSampleRate),
            PreprocessingStep.PreprocessingStepType.Rescaling => BuildRescaling(step.Rescaling, inputDimension, inputSampleRate),
            PreprocessingStep.PreprocessingStepType.Normalization => BuildNormalization(step.Normalization, inputDimension, inputSampleRate),
            PreprocessingStep.PreprocessingStepType.FourierTransform => BuildFft(step.Fft, inputDimension, inputSampleRate),
            
            _ => throw new InvalidOperationException($"Unknown or missing filter type: {step.Type}")
        };
    }

    private static (IDataPreprocessor, double) BuildImputation(ImputationOptions? opts, int dim, double hz)
    {
        ArgumentNullException.ThrowIfNull(opts);
        
        var method = opts.Method switch
        {
            ImputationOptions.ImputationMethod.ForwardFill => ImputationFilter.ImputationMethod.ForwardFill,
            ImputationOptions.ImputationMethod.ZeroFill => ImputationFilter.ImputationMethod.ZeroFill,
            _ => throw new ArgumentOutOfRangeException(nameof(opts.Method))
        };
        
        return (new ImputationFilter(method, dim), hz);
    }

    private static (IDataPreprocessor, double) BuildSmoothing(SmoothingOptions? opts, int dim, double hz)
    {
        ArgumentNullException.ThrowIfNull(opts);
        int window = opts.WindowSize ?? throw new ArgumentException("WindowSize missing");

        IDataPreprocessor filter = opts.Method switch
        {
            SmoothingOptions.SmoothingMethod.MovingAverage => new MovingAverageSmoother(dim, window),
            SmoothingOptions.SmoothingMethod.ExponentialSmoothing => new ExponentialSmoother(dim, window, opts.Gamma),
            _ => throw new ArgumentOutOfRangeException(nameof(opts.Method))
        };
        
        return (filter, hz);
    }

    private static (IDataPreprocessor, double) BuildResampling(ResamplingOptions? opts, int dim, double sourceHz)
    {
        ArgumentNullException.ThrowIfNull(opts);
        double targetHz = opts.TargetHz ?? throw new ArgumentException("TargetHz missing");

        var aggFunc = opts.AggregationFunctionUsed switch
        {
            ResamplingOptions.AggregationFunction.First => Resampler.AggregationFunction.First,
            ResamplingOptions.AggregationFunction.Last => Resampler.AggregationFunction.Last,
            ResamplingOptions.AggregationFunction.Max => Resampler.AggregationFunction.Max,
            ResamplingOptions.AggregationFunction.Min => Resampler.AggregationFunction.Min,
            ResamplingOptions.AggregationFunction.Mean => Resampler.AggregationFunction.Mean,
            _ => throw new ArgumentOutOfRangeException(nameof(opts.AggregationFunctionUsed))
        };

        return (new Resampler(dim, sourceHz, targetHz, aggFunc), targetHz);
    }

    private static (IDataPreprocessor, double) BuildReshaping(ReshapingOptions? opts, int dim, double hz)
    {
        ArgumentNullException.ThrowIfNull(opts);
        int targetDim = opts.TargetDimension ?? throw new ArgumentException("TargetDimension missing");

        var method = opts.Method switch
        {
            ReshapingOptions.ReshapeMethod.Interpolation => Reshaper.ReshapeMethod.Interpolation,
            ReshapingOptions.ReshapeMethod.Strict => Reshaper.ReshapeMethod.Strict,
            ReshapingOptions.ReshapeMethod.TruncateOrZeroFill => Reshaper.ReshapeMethod.TruncateOrZeroFill,
            _ => throw new ArgumentOutOfRangeException(nameof(opts.Method))
        };

        return (new Reshaper(dim, targetDim, method), hz);
    }

    private static (IDataPreprocessor, double) BuildRescaling(RescalingOptions? opts, int dim, double hz)
    {
        ArgumentNullException.ThrowIfNull(opts);

        IDataPreprocessor filter = opts.Method switch
        {
            RescalingOptions.RescalingMethod.Linear => new Rescaler(dim, sample =>
            {
                float m = opts.Multiplier;
                float o = opts.Offset;
                for (int i = 0; i < sample.Length; i++) sample[i] = (sample[i] * m) + o;
            }),
            RescalingOptions.RescalingMethod.Exponential => new Rescaler(dim, sample =>
            {
                for (int i = 0; i < sample.Length; i++) sample[i] = MathF.Exp(sample[i]);
            }),
            RescalingOptions.RescalingMethod.Logarithmic => new Rescaler(dim, sample =>
            {
                for (int i = 0; i < sample.Length; i++)
                    sample[i] = MathF.Sign(sample[i]) * MathF.Log(1f + MathF.Abs(sample[i]));
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(opts.Method))
        };

        return (filter, hz);
    }

    private static (IDataPreprocessor, double) BuildNormalization(NormalizationOptions? opts, int dim, double hz)
    {
        ArgumentNullException.ThrowIfNull(opts);

        IDataPreprocessor filter = opts.Method switch
        {
            NormalizationOptions.NormalizationMethod.MinMax => new MinMaxNormalizer(
                dim,
                globalMins: GetStatistic(dim, opts.FeatureMins, opts.MinBound, "minBound"),
                globalMaxes: GetStatistic(dim, opts.FeatureMaxes, opts.MaxBound, "maxBound")
            ),
            NormalizationOptions.NormalizationMethod.ZScore => new ZScoreNormalizer(
                dim,
                globalMeans: GetStatistic(dim, opts.FeatureMeans, opts.Mean, "mean"),
                globalStdDevs: GetStatistic(dim, opts.FeatureStdDevs, opts.StdDev, "stdDev")
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(opts.Method))
        };

        return (filter, hz);
    }

    private static (IDataPreprocessor, double) BuildFft(FftOptions? opts, int dim, double hz)
    {
        ArgumentNullException.ThrowIfNull(opts);
        int window = opts.WindowSize ?? throw new ArgumentException("WindowSize missing");
        int freqs = opts.NumberOfFrequenciesToKeep ?? throw new ArgumentException("NumberOfFrequenciesToKeep missing");

        return (new FftTransformer(dim, window, freqs, opts.IncludePhase), hz);
    }

    /// <summary>Returns the values of each feature, or repeats the shared value if there are none.</summary>
    private static float[] GetStatistic(int length, float[]? featureValues, float? sharedValue, string name)
    {
        if (featureValues is not null) return featureValues;
        if (sharedValue is null)
            throw new ArgumentException($"A normalization step has no {name}. 'dataset process' computes missing values.");
        
        float[] values = new float[length];
        Array.Fill(values, sharedValue.Value);
        return values;
    }
}
