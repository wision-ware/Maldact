using Google.Protobuf;
using Maldact.Backend.ML.Inference;
using Maldact.Backend.ML.Inference.OverlapMerging;
using Maldact.Backend.ML.ModelParameters;
using Maldact.Backend.ML.Modules;
using Maldact.Backend.ML.Packaging;
using Maldact.Backend.Preprocessing.Pipelines;
using Maldact.Common.Configuration.Extensions;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.ML.Consolidation;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;
using Microsoft.ML;
using Microsoft.ML.Data;
using TorchSharp;
using static TorchSharp.torch;

namespace Maldact.Backend.ML.Builders;

/// <summary>Creates inference engines from a deployment artifact.</summary>
/// <remarks>
/// Tree models are loaded once and shared by all engines. GRU and CNN models are loaded again for each engine.
/// </remarks>
public class InferenceEngineFactory : IInferenceEngineFactory
{
    private readonly DeploymentArtifact _artifact;
    private readonly torch.Device _torchDevice;
    
    private readonly MLContext? _mlContext;
    private readonly ITransformer? _cachedTreeModel;

    /// <summary>Reads the artifact and, for tree ensembles, loads the model.</summary>
    /// <param name="artifact">The artifact to serve.</param>
    /// <exception cref="ArgumentException">
    /// The artifact has no model specification or preprocessing contract, or the contract misses normalization
    /// values.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The artifact's parameters do not belong to its algorithm.
    /// </exception>
    public InferenceEngineFactory(DeploymentArtifact artifact)
    {
        _artifact = artifact ?? throw new ArgumentNullException(nameof(artifact));
        
        var spec = _artifact.Specification ?? throw new ArgumentException("Artifact is missing the Model Specification.", nameof(artifact));
        var contract = _artifact.Contract ?? throw new ArgumentException("Artifact is missing the Data Contract.", nameof(artifact));

        // artifacts of version 1.0.0 can lack them, and their models were trained on inconsistently scaled data
        if (contract.NeedsStatistics())
        {
            throw new ArgumentException(
                "The model does not contain the values its data was normalized with. " +
                "Run 'dataset process' and 'model train' again.", nameof(artifact));
        }
        
        _torchDevice = cuda.is_available() ? CUDA : CPU;

        if (spec.Algorithm == ModelSpecification.AlgorithmType.TreeEnsemble)
        {
            if (_artifact.Parameters is not TreeModelParameters treeParams)
                throw new InvalidOperationException($"Artifact parameters of type {_artifact.Parameters?.GetType().Name} do not match the TreeEnsemble algorithm.");

            var modelBytes = treeParams.ToBytes().ToArray();
            if (modelBytes.Length == 0)
                throw new InvalidOperationException("The TreeEnsemble model byte payload is empty.");

            _mlContext = new MLContext();
            using var stream = new MemoryStream(modelBytes);
            _cachedTreeModel = _mlContext.Model.Load(stream, out _);
        }
    }

    /// <inheritdoc />
    public IInferenceEngine Create(StreamTime sessionStartTime)
    {
        IRawInferenceEngine rawInferenceEngine;
        
        if (_artifact.Specification.Algorithm == ModelSpecification.AlgorithmType.TreeEnsemble)
        {
            int flatFeatureDimension = _artifact.Specification.WindowSize!.Value * _artifact.Specification.InputDimension!.Value;
            
            var schemaDef = SchemaDefinition.Create(typeof(TreeDataRow));
            schemaDef["Features"].ColumnType = new VectorDataViewType(NumberDataViewType.Single, flatFeatureDimension);
            
            var predictionEngine = _mlContext != null ? _mlContext.Model.CreatePredictionEngine<TreeDataRow, TreePrediction>(
                transformer: _cachedTreeModel,
                inputSchemaDefinition: schemaDef
            ) : throw new InvalidOperationException(
                "Tree model was not initialized correctly during factory construction.");

            rawInferenceEngine = _cachedTreeModel != null
                ? predictionEngine.GetRawTreeInference(_artifact.Specification)
                : throw new InvalidOperationException(
                    "Tree model was not initialized correctly during factory construction.");
        }
        else
        {
            rawInferenceEngine = _artifact.Specification.Algorithm switch
            {
                ModelSpecification.AlgorithmType.Gru or ModelSpecification.AlgorithmType.Cnn =>
                    _artifact.Parameters is TorchModelParameters torchParams 
                        ? _artifact.Specification.OverlapPoolingMethod switch
                        {
                            ModelSpecification.ResultOverlapTimePoolingMethod.Max 
                                => torchParams.GetRawTorchInference<MaxMerger>(_artifact.Specification),
                        
                            ModelSpecification.ResultOverlapTimePoolingMethod.Average 
                                => torchParams.GetRawTorchInference<AverageMerger>(_artifact.Specification),
                        
                            _ => throw new NotSupportedException($"Pooling method {_artifact.Specification.OverlapPoolingMethod} is not supported.")
                        }
                        : throw new InvalidOperationException("Artifact parameters do not match Torch algorithm types."),
                
                _ => throw new NotSupportedException($"Algorithm {_artifact.Specification.Algorithm} is not supported for inference.")
            };
        }
        
        var pipeline = _artifact.Contract.BuildPipeline();
        var consolidator = _artifact.ConsolidatorConfiguration.BuildConsolidator(sessionStartTime);
        
        return new InferenceEngine(rawInferenceEngine, consolidator, pipeline);
    }
}