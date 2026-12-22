using Maldact.Backend.ML.ModelParameters;
using Maldact.Backend.ML.Modules;
using Maldact.Core.Data;
using Maldact.Core.ML.Training;
using Microsoft.ML.Data;

namespace Maldact.Backend.ML.Training.Loops;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.ML;

/// <summary>Trains a tree ensemble with ML.NET, using one independent binary classifier per class.</summary>
/// <remarks>
/// Every classifier learns from all windows whether its own class is active. Several classes can therefore be active
/// at once, and a window without an event is a negative example for every class. The classifiers are saved as a single
/// ML.NET model that outputs one probability per class.
/// </remarks>
public class TreeTrainingLoop : ITrainingLoop
{
    /// <summary>The supported tree ensembles.</summary>
    public enum TreeType { RandomForest, XgBoost }

    private const string FeaturesColumn = nameof(TreeTrainingRow.Features);
    private const string ScoreColumn = "Score";
    private const string ProbabilityColumn = "Probability";

    // keeps the log-loss finite when a classifier is certain and wrong
    private const double MinProbability = 1e-7;
    
    /// <summary>The kind of ensemble. <see cref="TreeType.XgBoost"/> is trained with LightGBM.</summary>
    public required TreeType EnsembleType { get; init; }
    /// <summary>Number of trees per class.</summary>
    public required int NumberOfTrees { get; init; }
    /// <summary>Maximum depth of a tree. Applied as a limit of 2^depth leaves.</summary>
    public required int MaxDepth { get; init; }
    /// <summary>Number of classes.</summary>
    public required int NumClasses { get; init; }
    /// <summary>Seed for ML.NET, or <see langword="null"/> to leave it unseeded.</summary>
    public int? Seed { get; init; } = null;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The data loader returned no batches.</exception>
    /// <remarks>
    /// Reports progress twice: when training starts, and when it ends with the log-loss on the validation data, averaged over
    /// all windows and classes.
    /// </remarks>
    public async Task<IModelParameters> RunAsync(
        IFormattedLabeledTrainingDataLoader dataLoader, 
        IProgress<EpochMetrics>? progress = null, 
        CancellationToken cancellationToken = default)
    {
        return await Task.Run(() =>
        {
            progress?.Report(new EpochMetrics(0, 1, 0, 0, 0, 0));

            var mlContext = new MLContext(seed: Seed);

            // ML.NET needs to know the vector length up front
            var firstBatch = dataLoader.GenerateBatches().FirstOrDefault();
            if (firstBatch == null) throw new InvalidOperationException("Data loader yielded no training batches.");
            
            int featureDimension = (int)firstBatch.FeatureShape[1];
            var trainingWindows = UnrollBatches(dataLoader.GenerateBatches()).ToList();

            var classifiers = new List<ITransformer>(NumClasses);
            for (int c = 0; c < NumClasses; c++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                classifiers.Add(FitClassifier(mlContext, trainingWindows, c, featureDimension));
            }

            var schemaView = CreateDataView(mlContext, trainingWindows, 0, featureDimension);
            var trainedModel = CombineClassifiers(mlContext, classifiers, schemaView);

            cancellationToken.ThrowIfCancellationRequested();

            var validationWindows = UnrollBatches(dataLoader.GetValidationBatches()).ToList();
            double validationLoss = CalculateLogLoss(mlContext, trainedModel, validationWindows, featureDimension);

            using var memoryStream = new MemoryStream();
            mlContext.Model.Save(trainedModel, schemaView.Schema, memoryStream);

            progress?.Report(new EpochMetrics(1, 1, 0, validationLoss, 0, 0));

            return (IModelParameters)new TreeModelParameters(memoryStream.ToArray());
            
        }, cancellationToken);
    }

    /// <summary>Trains the classifier of one class. It outputs the class's probability in a column of its own.</summary>
    private ITransformer FitClassifier(
        MLContext mlContext, 
        IReadOnlyList<LabeledWindow> windows, 
        int classIndex, 
        int featureDimension)
    {
        // trees can't learn from a single label value, so predict that value for every window
        bool hasBothLabels = windows.Any(w => w.IsActive(classIndex)) && windows.Any(w => !w.IsActive(classIndex));

        IEstimator<ITransformer> trainer = hasBothLabels
            ? BuildTreeTrainer(mlContext)
            : mlContext.BinaryClassification.Trainers.Prior();

        return trainer
            .Append(mlContext.Transforms.CopyColumns(GetClassColumn(classIndex), ProbabilityColumn))
            .Fit(CreateDataView(mlContext, windows, classIndex, featureDimension));
    }

    /// <summary>
    /// Joins the classifiers into one model whose score column holds the probability of each class, in class order.
    /// </summary>
    private static ITransformer CombineClassifiers(
        MLContext mlContext, 
        IReadOnlyList<ITransformer> classifiers, 
        IDataView schemaView)
    {
        var classColumns = Enumerable.Range(0, classifiers.Count).Select(GetClassColumn).ToArray();
        var allClassifiers = new TransformerChain<ITransformer>(classifiers.ToArray());

        return allClassifiers.Append(
            mlContext.Transforms.Concatenate(ScoreColumn, classColumns).Fit(allClassifiers.Transform(schemaView)));
    }
    
    /// <summary>
    /// Creates the ML.NET trainer for the selected ensemble. All trainers output a calibrated probability.
    /// </summary>
    private IEstimator<ITransformer> BuildTreeTrainer(MLContext mlContext)
    {
        int leaves = (int)Math.Pow(2, MaxDepth);

        return EnsembleType switch
        {
            // unlike LightGBM, a forest only outputs a raw score
            TreeType.RandomForest => mlContext.BinaryClassification.Trainers
                .FastForest(numberOfLeaves: leaves, numberOfTrees: NumberOfTrees)
                .Append(mlContext.BinaryClassification.Calibrators.Platt()),
            
            TreeType.XgBoost => mlContext.BinaryClassification.Trainers
                .LightGbm(numberOfLeaves: leaves, numberOfIterations: NumberOfTrees),
            
            _ => throw new NotImplementedException($"Ensemble {EnsembleType} is not supported.")
        };
    }

    /// <summary>
    /// Computes the binary cross-entropy, averaged over all windows and classes, or 0 if there are no windows.
    /// </summary>
    private static double CalculateLogLoss(
        MLContext mlContext, 
        ITransformer model, 
        IReadOnlyList<LabeledWindow> windows, 
        int featureDimension)
    {
        if (windows.Count == 0) return 0;

        // the labels are read from the windows, so the class of the view doesn't matter
        var predictions = mlContext.Data.CreateEnumerable<TreePrediction>(
            model.Transform(CreateDataView(mlContext, windows, 0, featureDimension)), 
            reuseRowObject: true);

        return windows.Zip(predictions, (window, prediction) => prediction.Probabilities
                .Select((p, c) => Math.Clamp(window.IsActive(c) ? p : 1.0 - p, MinProbability, 1.0))
                .Average(p => -Math.Log(p)))
            .Average();
    }

    /// <summary>Presents the windows to ML.NET, labeled for one class. The features are not copied.</summary>
    private static IDataView CreateDataView(
        MLContext mlContext, 
        IReadOnlyList<LabeledWindow> windows, 
        int classIndex, 
        int featureDimension)
    {
        var schemaDef = SchemaDefinition.Create(typeof(TreeTrainingRow));
        schemaDef[FeaturesColumn].ColumnType = new VectorDataViewType(NumberDataViewType.Single, featureDimension);

        return mlContext.Data.LoadFromEnumerable(
            windows.Select(w => new TreeTrainingRow { Features = w.Features, Label = w.IsActive(classIndex) }), 
            schemaDef);
    }

    private static string GetClassColumn(int classIndex) => $"{ProbabilityColumn}{classIndex}";

    /// <summary>Splits batches into single windows.</summary>
    private IEnumerable<LabeledWindow> UnrollBatches(IEnumerable<FormattedLabeledBatch> batches)
    {
        foreach (var batch in batches)
        {
            int batchSize = (int)batch.FeatureShape[0];
            int flatDim = (int)batch.FeatureShape[1];

            for (int b = 0; b < batchSize; b++)
            {
                yield return new LabeledWindow(
                    batch.FlattenedFeatures.AsSpan(b * flatDim, flatDim).ToArray(),
                    batch.FlattenedTargets.AsSpan(b * NumClasses, NumClasses).ToArray());
            }
        }
    }

    /// <summary>A flattened window with one target per class.</summary>
    private sealed record LabeledWindow(float[] Features, float[] Targets)
    {
        public bool IsActive(int classIndex) => Targets[classIndex] > 0.5f;
    }
}
