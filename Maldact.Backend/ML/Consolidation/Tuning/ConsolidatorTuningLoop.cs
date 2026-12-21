using System.Buffers;
using System.Runtime.InteropServices;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.ML.Inference;
using Maldact.Core.ML.Training;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Consolidation.Tuning;

/// <summary>Scores each candidate by the F1 score of its detected events.</summary>
/// <remarks>
/// The model runs only once. Its predictions are saved to a temporary file and replayed for every candidate. A
/// detected event is correct if it has the class of a labeled event and an intersection over union of at least 0.5
/// with it. Each labeled event can be matched once.
/// </remarks>
public class ConsolidatorTuningLoop : IConsolidatorTuningLoop
{
    private readonly IRawInferenceEngine _rawInference;
    private const float OverlapMatchPercentage = 0.5f;
    private readonly int _maxIterations;
    

    /// <param name="rawInference">The trained model.</param>
    /// <param name="maxIterations">Maximum number of candidates to evaluate.</param>
    public ConsolidatorTuningLoop(IRawInferenceEngine rawInference, int maxIterations)
    {
        _rawInference = rawInference;
        _maxIterations = maxIterations;
    }

    /// <inheritdoc />
    public async Task<ConsolidatorConfiguration> RunAsync(
        IRawContinuousLabeledDataLoader dataLoader, 
        IConsolidatorOptimizer optimizer,
        IProgress<TuningMetrics>? progress = null,
        CancellationToken token = default)
    {
        string tempFilePath = Path.GetTempFileName();

        try
        {
            return await Task.Run(() =>
            {
                // run the model once and save its predictions
                using (var fs = new FileStream(tempFilePath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 131072))
                using (var writer = new BinaryWriter(fs))
                {
                    foreach (float[][] window in dataLoader.GetContinuousWindows())
                    {
                        token.ThrowIfCancellationRequested();
                        if (window.Length == 0) continue;

                        int featureDim = window[0].Length;

                        using (var chunk = new PipelineChunk(window, featureDim))
                        {
                            _rawInference.Classify(chunk);

                            ReadOnlySpan<float> probabilities = chunk.CurrentData;
                            writer.Write(probabilities.Length); 
                            
                            if (probabilities.Length > 0)
                            {
                                ReadOnlySpan<byte> byteSpan = MemoryMarshal.Cast<float, byte>(probabilities);
                                writer.Write(byteSpan); 
                            }
                        }
                    }
                }

                var groundTruth = dataLoader.GetGroundTruthEvents();
                
                float bestScore = -1f;
                ConsolidatorConfiguration? bestConfig = null;
                int iteration = 0;
                
                float? latestScore = null;
                var candidate = optimizer.SuggestNext(latestScore);
                
                while (candidate != null && iteration < _maxIterations)
                {
                    token.ThrowIfCancellationRequested();
                    var predictedEvents = new List<ResultEntry>();

                    // replay the predictions through the candidate
                    using (var fs = new FileStream(tempFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 131072))
                    using (var reader = new BinaryReader(fs))
                    {
                        while (fs.Position < fs.Length)
                        {
                            int totalFloats = reader.ReadInt32();
                            if (totalFloats > 0)
                            {
                                int totalBytes = totalFloats * sizeof(float);
                                byte[] readBuffer = ArrayPool<byte>.Shared.Rent(totalBytes);
                                
                                int bytesRead = fs.Read(readBuffer, 0, totalBytes);
                                
                                using (var chunk = PipelineChunk.Rent(totalFloats, 1))
                                {
                                    chunk.LoadInferredStateFromBytes(readBuffer, 0, bytesRead);
                                    
                                    candidate.Consolidate(chunk);
                                    predictedEvents.AddRange(chunk.YieldFinal());
                                }
                                
                                ArrayPool<byte>.Shared.Return(readBuffer);
                            }
                        }
                    }

                    latestScore = CalculateF1Score(predictedEvents.ToArray(), groundTruth);

                    if (latestScore.Value > bestScore)
                    {
                        bestScore = latestScore.Value;
                        bestConfig = candidate.GetConsolidatorConfiguration();
                    }
                    
                    progress?.Report(new TuningMetrics(
                        iteration + 1,
                        _maxIterations,
                        bestConfig?.GetType().Name.Replace("Configuration", "") ?? "None",
                        bestScore,
                        latestScore.Value
                    ));
                    
                    candidate = optimizer.SuggestNext(latestScore);
                    iteration++;
                }

                if (bestConfig == null)
                    throw new InvalidOperationException("Optimizer yielded no candidates!");

                return bestConfig;

            }, token);
        }
        finally
        {
            if (File.Exists(tempFilePath))
            {
                File.Delete(tempFilePath);
            }
        }
    }
    
    /// <summary>Matches detected events to labeled ones and computes the F1 score.</summary>
    private float CalculateF1Score(ResultEntry[] predicted, AbsoluteEvent[] groundTruth)
    {
        int truePositives = 0;
        int falsePositives = 0;

        var claimedTruths = new HashSet<string>(); 

        foreach (var pred in predicted)
        {
            AbsoluteEvent? bestMatch = null;
            float highestIoU = 0f;

            foreach (var gt in groundTruth)
            {
                if (gt.Class.ClassName != pred.Classification.ClassName) continue; 
                if (claimedTruths.Contains(gt.Id)) continue;

                float iou = CalculateIoU(pred, gt);
                if (iou >= OverlapMatchPercentage && iou > highestIoU)
                {
                    highestIoU = iou;
                    bestMatch = gt;
                }
            }

            if (bestMatch != null)
            {
                truePositives++;
                claimedTruths.Add(bestMatch.Id);
            }
            else
            {
                falsePositives++;
            }
        }

        int falseNegatives = groundTruth.Length - claimedTruths.Count;

        if (truePositives == 0) return 0f;
        
        float precision = (float)truePositives / (truePositives + falsePositives);
        float recall = (float)truePositives / (truePositives + falseNegatives);

        return 2 * (precision * recall) / (precision + recall);
    }

    /// <summary>Computes the intersection over union of two events in time.</summary>
    private static float CalculateIoU(ResultEntry pred, AbsoluteEvent gt)
    {
        long startMax = Math.Max(pred.StartTime.AsRelative().Ticks, gt.StartOffset.Ticks);
        long endMin = Math.Min(pred.EndTime.AsRelative().Ticks, gt.EndOffset.Ticks);

        long overlap = Math.Max(0, endMin - startMax);
        if (overlap == 0) return 0f;

        long union = (pred.EndTime.AsRelative().Ticks - pred.StartTime.AsRelative().Ticks)
                     + (gt.EndOffset.Ticks - gt.StartOffset.Ticks)
                     - overlap;

        return (float)overlap / union;
    }
}