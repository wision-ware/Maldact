using Maldact.Backend.ML.Inference;
using Maldact.Backend.ML.Inference.OverlapMerging;
using Maldact.Backend.ML.ModelParameters;
using Maldact.Backend.ML.Modules;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.ML.Inference;
using Maldact.Core.ML.Training;
using Microsoft.ML;
using Microsoft.ML.Data;
using TorchSharp;
using static TorchSharp.torch;

namespace Maldact.Backend.ML.Builders;

/// <summary>Creates raw inference engines from trained parameters.</summary>
public static class RawInferenceBuilderExtensions
{
    /// <summary>Creates the inference engine for a model of any type.</summary>
    /// <param name="parameters">The trained parameters.</param>
    /// <param name="specification">The model they belong to.</param>
    /// <param name="preWarmedTreeEngine">
    /// An already loaded tree model. If <see langword="null"/>, tree models are loaded from
    /// <paramref name="parameters"/>.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// The parameters do not belong to the specification's algorithm.
    /// </exception>
    /// <exception cref="NotSupportedException">The algorithm or overlap pooling method is unknown.</exception>
    public static IRawInferenceEngine GetRawInference(
        this IModelParameters parameters,
        ModelSpecification specification,
        PredictionEngine<TreeDataRow, TreePrediction>? preWarmedTreeEngine = null)
    {
        if (specification.Algorithm is ModelSpecification.AlgorithmType.TreeEnsemble && preWarmedTreeEngine == null)
        {
            if (parameters is not TreeModelParameters treeParams)
                throw new InvalidOperationException("Parameters must be of type TreeModelParameters for TreeEnsemble algorithms.");

            var mlContext = new MLContext();
            using var stream = new MemoryStream(treeParams.ToBytes().ToArray());
            var cachedTreeModel = mlContext.Model.Load(stream, out _);
            
            int flatFeatureDimension = specification.WindowSize!.Value * specification.InputDimension!.Value;
            var schemaDef = SchemaDefinition.Create(typeof(TreeDataRow));
            schemaDef["Features"].ColumnType = new VectorDataViewType(NumberDataViewType.Single, flatFeatureDimension);
            
            preWarmedTreeEngine = mlContext.Model.CreatePredictionEngine<TreeDataRow, TreePrediction>(
                transformer: cachedTreeModel,
                inputSchemaDefinition: schemaDef
            );
        }
        
        return specification.Algorithm switch
        {
            ModelSpecification.AlgorithmType.Gru or ModelSpecification.AlgorithmType.Cnn =>
                parameters is TorchModelParameters torchParams 
                    ? specification.OverlapPoolingMethod switch
                    {
                        ModelSpecification.ResultOverlapTimePoolingMethod.Max 
                            => torchParams.GetRawTorchInference<MaxMerger>(specification),
                        
                        ModelSpecification.ResultOverlapTimePoolingMethod.Average 
                            => torchParams.GetRawTorchInference<AverageMerger>(specification),
                        
                        _ => throw new NotSupportedException($"Pooling method {specification.OverlapPoolingMethod} is not supported.")
                    }
                    : throw new InvalidOperationException("Parameters must be of type TorchModelParameters for deep learning algorithms."),

            ModelSpecification.AlgorithmType.TreeEnsemble => 
                (preWarmedTreeEngine ?? throw new InvalidOperationException("Tree model failed to initialize."))
                .GetRawTreeInference(specification),
            
            _ => throw new NotSupportedException($"Algorithm {specification.Algorithm} is not supported for inference.")
        };
    }

    /// <summary>Loads a GRU or CNN model, on the GPU if CUDA is available.</summary>
    /// <typeparam name="TMerger">How to combine overlapping windows.</typeparam>
    /// <param name="parameters">The trained weights.</param>
    /// <param name="specification">The model they belong to.</param>
    /// <exception cref="InvalidOperationException">The specification has no parameters for its algorithm.</exception>
    public static TorchInferenceEngine<TMerger> GetRawTorchInference<TMerger>(
        this TorchModelParameters parameters,
        ModelSpecification specification) where TMerger : struct, IOverlapMerger
    {
        var torchDevice = cuda.is_available() ? CUDA : CPU;
        var inputDimension = specification.InputDimension ?? 1;
        var outputDimension = specification.OutputDimension ?? 1;
        var windowSize = specification.WindowSize ?? 1;
        var windowStride = specification.WindowStride ?? 1;
        
        nn.Module<Tensor, Tensor> model = specification.Algorithm == ModelSpecification.AlgorithmType.Gru
            ? (specification.Gru ?? throw new InvalidOperationException("GRU specification missing.")).BuildModule("GruInference", inputDimension, outputDimension)
            : (specification.Cnn ?? throw new InvalidOperationException("CNN specification missing.")).BuildModule("CnnInference", inputDimension, outputDimension);
        
        using var stream = new MemoryStream(parameters.ToBytes().ToArray());
        model.load(stream);

        model.to(torchDevice);
        model.eval();

        return new TorchInferenceEngine<TMerger>(
            model: model,
            device: torchDevice,
            seqLength: windowSize,
            featureDim: inputDimension,
            stride: windowStride,
            numClasses: outputDimension
        );
    }

    /// <summary>Wraps a loaded tree model.</summary>
    /// <param name="predictionEngine">The loaded model.</param>
    /// <param name="specification">Supplies the input and output sizes and the window size and stride.</param>
    public static IRawInferenceEngine GetRawTreeInference(
        this PredictionEngine<TreeDataRow,TreePrediction> predictionEngine,
        ModelSpecification specification)
    {
        var inputDimension = specification.InputDimension ?? 1;
        var outputDimension = specification.OutputDimension ?? 1;
        var windowSize = specification.WindowSize ?? 1;
        var windowStride = specification.WindowStride ?? 1;

        return new TreeInferenceEngine(
            model: predictionEngine,
            seqLength: windowSize,
            featureDim: inputDimension,
            stride: windowStride,
            numClasses: outputDimension
        );
    }
}