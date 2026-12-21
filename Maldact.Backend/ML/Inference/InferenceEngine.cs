using Maldact.Core.Data;
using Maldact.Core.ML.Consolidation;
using Maldact.Core.ML.Inference;
using Maldact.Core.Preprocessing;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Inference;

/// <summary>Runs preprocessing, the model, and consolidation in sequence on the thread pool.</summary>
public sealed class InferenceEngine : IInferenceEngine
{
    private readonly IRawInferenceEngine _rawInferenceEngine;
    private readonly IResultConsolidator _resultConsolidator;
    private readonly IDataPreprocessor _pipeline;

    /// <summary>Creates an engine for one stream.</summary>
    /// <param name="rawInferenceEngine">The model. Disposed together with this engine.</param>
    /// <param name="resultConsolidator">Turns the model's output into events.</param>
    /// <param name="pipeline">The preprocessing pipeline.</param>
    public InferenceEngine(
        IRawInferenceEngine rawInferenceEngine,
        IResultConsolidator resultConsolidator,
        IDataPreprocessor pipeline)
    {
        _rawInferenceEngine = rawInferenceEngine ?? throw new ArgumentNullException(nameof(rawInferenceEngine));
        _resultConsolidator = resultConsolidator ?? throw new ArgumentNullException(nameof(resultConsolidator));
        _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
    }

    /// <inheritdoc />
    public int InputDimension => _pipeline.InputDimension;

    /// <inheritdoc />
    public Task<ResultEntry[]> ClassifyAsync(PipelineChunk chunk, CancellationToken ct = default)
    {
        if (chunk == null) throw new ArgumentNullException(nameof(chunk));

        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            _pipeline.Process(chunk);
            
            ct.ThrowIfCancellationRequested();
            _rawInferenceEngine.Classify(chunk);
            
            ct.ThrowIfCancellationRequested();
            _resultConsolidator.Consolidate(chunk);
            
            return chunk.YieldFinal();
            
        }, ct);
    }

    /// <summary>Disposes the model.</summary>
    public void Dispose()
    {
        _rawInferenceEngine.Dispose();
        GC.SuppressFinalize(this);
    }
}