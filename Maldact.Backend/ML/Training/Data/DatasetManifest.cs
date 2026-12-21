using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.ML;
using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Training.Data;

/// <summary>Source-generated JSON metadata for dataset manifests.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(DatasetManifest))]
[JsonSerializable(typeof(StreamManifest))]
[JsonSerializable(typeof(EventManifest))]
internal partial class DatasetJsonContext : JsonSerializerContext;

/// <summary>A labeled event in a stream.</summary>
public record EventManifest
{
    /// <summary>Name of the event's class. Stored as <c>class</c> in JSON.</summary>
    [JsonPropertyName("class")]
    public required string ClassLabel { get; init; }
    
    /// <summary>Start of the event, in milliseconds from the start of the stream.</summary>
    public required double StartMs { get; init; }
    
    /// <summary>End of the event, in milliseconds from the start of the stream.</summary>
    public required double EndMs { get; init; }

    /// <summary>Checks that the event starts before it ends.</summary>
    /// <exception cref="InvalidDataException">The event does not start before it ends.</exception>
    public void Validate()
    {
        if (StartMs >= EndMs) 
            throw new InvalidDataException(
                $"Event '{ClassLabel}' has invalid timestamps: Start ({StartMs}) >= End ({EndMs}).");
    }
    
    /// <summary>Converts the event for use in training.</summary>
    /// <param name="classLookup">The model's classes by name.</param>
    /// <exception cref="InvalidDataException">The event's class is unknown.</exception>
    public AbsoluteEvent ToAbsoluteEvent(IReadOnlyDictionary<string, ClassificationClass> classLookup)
    {
        if (!classLookup.TryGetValue(ClassLabel, out var mappedClass))
        {
            throw new InvalidDataException(
                $"Manifest contains event for '{ClassLabel}', but this class is not defined in your model specification.");
        }

        return new AbsoluteEvent
        {
            Class = mappedClass,
            StartOffset = TimeSpan.FromMilliseconds(StartMs),
            EndOffset = TimeSpan.FromMilliseconds(EndMs)
        };
    }
}

/// <summary>A recording in the dataset and its labeled events.</summary>
public record StreamManifest
{
    /// <summary>
    /// Path of the recording, relative to the dataset directory. The file holds little-endian 32-bit floats, one
    /// frame after another.
    /// </summary>
    public required string FileName { get; init; }
    
    /// <summary>Length of the recording, in milliseconds.</summary>
    public required double DurationMs { get; init; }
    
    /// <summary>The labeled events.</summary>
    public List<EventManifest> Events { get; init; } = new();

    /// <summary>Checks that the file exists and that no event is invalid or ends after the recording.</summary>
    /// <param name="datasetDirectory">The directory that contains the recording.</param>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">An event is invalid or ends after the recording.</exception>
    public void Validate(string datasetDirectory)
    {
        string fullPath = Path.Combine(datasetDirectory, FileName);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException(
                $"Manifest references missing binary file: {fullPath}");

        foreach (var ev in Events)
        {
            ev.Validate();
            if (ev.EndMs > DurationMs)
                throw new InvalidDataException(
                    $"Event '{ev.ClassLabel}' ends after the stream duration in {FileName}.");
        }
    }
}

/// <summary>
/// Describes a dataset: its recordings, labels and, once preprocessed, the preprocessing it went through.
/// </summary>
public record DatasetManifest
{
    /// <summary>Human-readable name of the dataset.</summary>
    public required string DatasetName { get; init; }
    
    /// <summary>Sample rate shared by all recordings, in Hz.</summary>
    public required double GlobalSampleRateHz { get; init; }
    
    /// <summary>Recordings to train on.</summary>
    public List<StreamManifest> TrainingStreams { get; init; } = [];
    
    /// <summary>Recordings to validate on and to tune the consolidator with.</summary>
    public List<StreamManifest> CrossValidationStreams { get; init; } = [];
    
    /// <summary>Names of all classes. Their order defines the order of the model's outputs.</summary>
    public required string[] Classes { get; init; }
    
    /// <summary>The preprocessing that was applied, or <see langword="null"/> for a raw dataset.</summary>
    public PreprocessingContract? Preprocessing { get; init; }
    
    /// <summary>Whether the dataset has been preprocessed.</summary>
    public bool TrainingReady => Preprocessing is not null;
    
    /// <summary>Checks the sample rate, all recordings, and the preprocessing contract if there is one.</summary>
    /// <param name="datasetDirectory">The directory that contains the dataset.</param>
    /// <exception cref="FileNotFoundException">A recording does not exist.</exception>
    /// <exception cref="InvalidDataException">
    /// The manifest is inconsistent, or has no training or no cross-validation recordings.
    /// </exception>
    public void Validate(string datasetDirectory)
    {
        if (GlobalSampleRateHz <= 0) 
            throw new InvalidDataException("GlobalSampleRateHz must be greater than zero.");
            
        if (TrainingStreams.Count == 0)
            throw new InvalidDataException("Dataset contains no training streams.");
        
        if (CrossValidationStreams.Count == 0)
            throw new InvalidDataException("Dataset contains no cross-validation streams.");

        foreach (var stream in TrainingStreams)
        {
            stream.Validate(datasetDirectory);
        }
        
        foreach (var stream in CrossValidationStreams)
        {
            stream.Validate(datasetDirectory);
        }
        
        if (Preprocessing is not null)
        {
            var validationContext = new ValidationContext(Preprocessing);
            var validationResults = new List<ValidationResult>();

            bool isValid = Validator.TryValidateObject(Preprocessing, validationContext, validationResults, validateAllProperties: true);

            if (!isValid)
            {
                var errors = string.Join("\n", validationResults.Select(r => $"- {r.ErrorMessage}"));
                throw new InvalidDataException($"Dataset preprocessing contract is invalid:\n{errors}");
            }
        }
    }
}