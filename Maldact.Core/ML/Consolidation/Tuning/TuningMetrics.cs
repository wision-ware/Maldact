namespace Maldact.Core.ML.Consolidation.Tuning;

/// <summary>Progress of consolidator tuning after one candidate.</summary>
/// <param name="CurrentIteration">Number of candidates evaluated so far.</param>
/// <param name="MaxIterations">Maximum number of candidates to evaluate.</param>
/// <param name="BestAlgorithm">Name of the best algorithm so far.</param>
/// <param name="BestScore">F1 score of the best candidate so far.</param>
/// <param name="LatestScore">F1 score of the latest candidate.</param>
public readonly record struct TuningMetrics(
    int CurrentIteration, 
    int MaxIterations, 
    string BestAlgorithm, 
    float BestScore, 
    float LatestScore);