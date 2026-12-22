using System.Buffers;
using System.Runtime.InteropServices;
using System.Text.Json;
using Maldact.Common.Configuration.Extensions;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Training.Data;

/// <summary>Reads training and validation data from a preprocessed dataset. Reading is thread-safe.</summary>
public class ManifestDataset : IDisposable, IRawContinuousLabeledDataLoader, IRawLabeledTrainingDataLoader
{
    private const int BufferSize = 4096;
    private const double SampleRateToleranceHz = 1e-6;
    
    private readonly string _datasetDirectory;
    private readonly DatasetManifest _manifest;
    
    private readonly Dictionary<string, FileStream> _openTrainingStreams = new();
    private readonly Dictionary<string, FileStream> _openCrossValidationStreams = new();
    private readonly Dictionary<string, List<AbsoluteEvent>> _parsedEvents = new();
    
    private readonly Random _rng;

    /// <inheritdoc />
    public double SampleRateHz => _manifest.GlobalSampleRateHz;

    /// <inheritdoc />
    public ClassificationClass[] Classes { get; }

    /// <summary>The preprocessing that was applied to the dataset.</summary>
    public PreprocessingContract? Preprocessing => _manifest.Preprocessing;

    private ManifestDataset(string datasetDirectory, DatasetManifest manifest, int? rngSeed)
    {
        _datasetDirectory = datasetDirectory;
        _manifest = manifest;
        Classes = manifest.Classes.Select(name => new ClassificationClass(name)).ToArray();
        _rng = new Random(rngSeed ?? Environment.TickCount);
    }

    /// <summary>Opens a preprocessed dataset.</summary>
    /// <param name="directoryPath">Directory that contains <c>dataset.processed.json</c>.</param>
    /// <param name="rngSeed">
    /// Seed for picking random windows, or <see langword="null"/> for a different order on every run.
    /// </param>
    /// <exception cref="FileNotFoundException">The manifest or one of its recordings does not exist.</exception>
    /// <exception cref="InvalidDataException">
    /// The manifest is invalid, its sample rate is not the rate that its preprocessing produces, or its
    /// preprocessing misses normalization values.
    /// </exception>
    public static async Task<ManifestDataset> LoadAsync(string directoryPath, int? rngSeed)
    {
        // todo implement default name passing to decouple form DatasetBaker
        string manifestPath = Path.Combine(directoryPath, DatasetBaker.BakedManifestName);
        if (!File.Exists(manifestPath))
            throw new FileNotFoundException($"No {DatasetBaker.BakedManifestName} found in {directoryPath}");

        using var jsonStream = File.OpenRead(manifestPath);
        var manifest = await JsonSerializer.DeserializeAsync(jsonStream, DatasetJsonContext.Default.DatasetManifest)
                       ?? throw new InvalidDataException("Manifest JSON is empty or invalid");
        
        manifest.Validate(directoryPath);

        // datasets processed by version 1.0.0 kept the raw sample rate after resampling
        if (manifest.Preprocessing is { } contract && contract.ChangesSampleRate()
            && Math.Abs(manifest.GlobalSampleRateHz - contract.GetSampleRate()) > SampleRateToleranceHz)
        {
            throw new InvalidDataException(
                $"The processed dataset is stored as {manifest.GlobalSampleRateHz} Hz, but its preprocessing contract " +
                $"produces {contract.GetSampleRate()} Hz. Run 'dataset process' again.");
        }

        // version 1.0.0 did not store them, and scaled each chunk of the data differently
        if (manifest.Preprocessing?.NeedsStatistics() == true)
        {
            throw new InvalidDataException(
                "The processed dataset does not contain the values it was normalized with. Run 'dataset process' again.");
        }

        var dataset = new ManifestDataset(directoryPath, manifest, rngSeed);
        dataset.InitializeFileStreams();
        
        return dataset;
    }

    /// <summary>Opens all recordings and converts their events.</summary>
    private void InitializeFileStreams()
    {
        var eventLookup = Classes.ToDictionary(c => c.ClassName, c => c);

        InitializeStreamType(_openTrainingStreams, _manifest.TrainingStreams, eventLookup);
        InitializeStreamType(_openCrossValidationStreams, _manifest.CrossValidationStreams, eventLookup);

        void InitializeStreamType(Dictionary<string, FileStream> streams, List<StreamManifest> streamInfos, Dictionary<string, ClassificationClass> lookup)
        {
            foreach (var streamInfo in streamInfos)
            {
                string fullPath = Path.Combine(_datasetDirectory, streamInfo.FileName);

                streams[streamInfo.FileName] = new FileStream(
                    fullPath, 
                    FileMode.Open, 
                    FileAccess.Read, 
                    FileShare.Read, 
                    bufferSize: BufferSize, 
                    useAsync: false);

                _parsedEvents[streamInfo.FileName] = streamInfo.Events
                    .Select(dto => dto.ToAbsoluteEvent(lookup))
                    .ToList();
            }
        }
    }

    /// <inheritdoc />
    public RawTrainingWindow GetRandomTrainingWindow(TimeSpan windowDuration)
    {
        if (!_manifest.TrainingReady) 
            throw new InvalidOperationException("The dataset lacks a preprocessing contract and is not ready for training.");

        int featureDimension = _manifest.Preprocessing?.FinalReshaping!.TargetDimension 
                               ?? throw new InvalidDataException("Dataset preprocessing contract is invalid.");
        
        StreamManifest randomStreamInfo;
        double randomStartMs;

        // Random isn't thread-safe
        lock (_rng)
        {
            randomStreamInfo = _manifest.TrainingStreams[_rng.Next(_manifest.TrainingStreams.Count)];
            double maxStartMs = randomStreamInfo.DurationMs - windowDuration.TotalMilliseconds;
            
            if (maxStartMs <= 0) 
                throw new InvalidOperationException($"Stream {randomStreamInfo.FileName} is shorter than the requested window duration!");

            randomStartMs = _rng.NextDouble() * maxStartMs;
        }

        var fileStream = _openTrainingStreams[randomStreamInfo.FileName];
        var streamEvents = _parsedEvents[randomStreamInfo.FileName];

        var startOffset = TimeSpan.FromMilliseconds(randomStartMs);
        var endOffset = startOffset + windowDuration;

        long startSampleIndex = (long)Math.Round(startOffset.TotalSeconds * SampleRateHz);
        int windowSamples = (int)Math.Round(windowDuration.TotalSeconds * SampleRateHz);
        long byteOffset = startSampleIndex * featureDimension * sizeof(float);

        float[][] features = ReadFeatureWindow(fileStream, byteOffset, windowSamples, featureDimension);
        
        var overlappingEvents = streamEvents.Where(ev => 
            ev.StartOffset < endOffset && ev.EndOffset > startOffset
        ).ToList();

        return new RawTrainingWindow(
            features, 
            overlappingEvents, 
            startOffset, 
            endOffset
        );
    }
    
    /// <inheritdoc />
    public IEnumerable<RawTrainingWindow> GetSequentialWindows(TimeSpan windowDuration, TimeSpan stride)
    {
        int featureDimension = _manifest.Preprocessing?.FinalReshaping!.TargetDimension 
                               ?? throw new InvalidDataException("Dataset preprocessing contract is invalid.");
        
        foreach (var streamInfo in _manifest.CrossValidationStreams)
        {
            var fileStream = _openCrossValidationStreams[streamInfo.FileName];
            var streamEvents = _parsedEvents[streamInfo.FileName];
        
            TimeSpan currentOffset = TimeSpan.Zero;
        
            while (currentOffset + windowDuration <= TimeSpan.FromMilliseconds(streamInfo.DurationMs))
            {
                long startSampleIndex = (long)Math.Round(currentOffset.TotalSeconds * SampleRateHz);
                int windowSamples = (int)Math.Round(windowDuration.TotalSeconds * SampleRateHz);
                long byteOffset = startSampleIndex * featureDimension * sizeof(float);

                float[][] features = ReadFeatureWindow(fileStream, byteOffset, windowSamples, featureDimension);
        
                var overlappingEvents = streamEvents.Where(ev => 
                    ev.StartOffset < currentOffset + windowDuration && ev.EndOffset > currentOffset
                ).ToList();

                yield return new RawTrainingWindow(
                    features, 
                    overlappingEvents, 
                    currentOffset, 
                    currentOffset + windowDuration
                );
            
                currentOffset += stride;
            }
        }
    } 
    
    /// <inheritdoc />
    IEnumerable<float[][]> IRawContinuousLabeledDataLoader.GetContinuousWindows()
    {
        int featureDim = _manifest.Preprocessing?.FinalReshaping!.TargetDimension 
                         ?? throw new InvalidDataException("Dataset preprocessing contract is invalid.");
        
        int bytesPerFrame = featureDim * sizeof(float);
        
        // the rented array can be larger than requested, so use only a whole number of frames
        int bytesPerRead = BufferSize * bytesPerFrame;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(bytesPerRead);
        try
        {
            foreach (var streamInfo in _manifest.CrossValidationStreams)
            {
                var fileStream = _openCrossValidationStreams[streamInfo.FileName];
                long currentByteOffset = 0;

                int bytesRead;
                while ((bytesRead = RandomAccess.Read(fileStream.SafeFileHandle, buffer.AsSpan(0, bytesPerRead), currentByteOffset)) > 0)
                {
                    int framesRead = bytesRead / bytesPerFrame;
                    if (framesRead == 0) break; 

                    // a read can end inside a frame, and the next read must start at that frame
                    currentByteOffset += framesRead * bytesPerFrame;

                    Span<float> flatFloats = MemoryMarshal.Cast<byte, float>(buffer.AsSpan(0, framesRead * bytesPerFrame));

                    float[][] chunk = new float[framesRead][];
                    for (int i = 0; i < framesRead; i++)
                    {
                        chunk[i] = new float[featureDim];
                        flatFloats.Slice(i * featureDim, featureDim).CopyTo(chunk[i]);
                    }

                    yield return chunk;
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
    
    /// <inheritdoc />
    AbsoluteEvent[] IRawContinuousLabeledDataLoader.GetGroundTruthEvents()
    {
        int featureDim = _manifest.Preprocessing?.FinalReshaping!.TargetDimension 
                         ?? throw new InvalidDataException("Dataset preprocessing contract is invalid.");
        
        int bytesPerFrame = featureDim * sizeof(float);

        var absoluteEvents = new List<AbsoluteEvent>();
        TimeSpan cumulativeTime = TimeSpan.Zero;

        foreach (var streamInfo in _manifest.CrossValidationStreams)
        {
            var streamEvents = _parsedEvents[streamInfo.FileName];

            // recordings are joined into one timeline, so shift events by the length of the previous recordings
            foreach (var ev in streamEvents)
            {
                absoluteEvents.Add(new AbsoluteEvent
                    {
                        Class = ev.Class,
                        StartOffset = ev.StartOffset + cumulativeTime,
                        EndOffset = ev.EndOffset + cumulativeTime,
                    }
                );
            }

            // use the real file length, which can differ from the duration in the manifest
            var fileStream = _openCrossValidationStreams[streamInfo.FileName];
            long totalFrames = fileStream.Length / bytesPerFrame;
            
            double fileElapsedSeconds = totalFrames / SampleRateHz;
            cumulativeTime += TimeSpan.FromSeconds(fileElapsedSeconds);
        }

        return absoluteEvents.ToArray();
    }

    /// <summary>Reads consecutive frames from a file.</summary>
    /// <param name="fileStream">The file to read from.</param>
    /// <param name="byteOffset">Position of the first frame, in bytes.</param>
    /// <param name="windowSamples">Number of frames to read.</param>
    /// <param name="featureDimension">Number of features per frame.</param>
    /// <returns>The frames, indexed as [timestep][feature].</returns>
    /// <exception cref="EndOfStreamException">The file ends before the last frame.</exception>
    private float[][] ReadFeatureWindow(FileStream fileStream, long byteOffset, int windowSamples, int featureDimension)
    {
        int bytesToRead = windowSamples * featureDimension * sizeof(float);
        
        byte[] buffer = ArrayPool<byte>.Shared.Rent(bytesToRead);
        try
        {
            // RandomAccess doesn't move the shared file position, so threads can read in parallel
            int bytesRead = RandomAccess.Read(fileStream.SafeFileHandle, buffer.AsSpan(0, bytesToRead), byteOffset);
            if (bytesRead != bytesToRead)
                throw new EndOfStreamException($"Failed to read full window. Expected {bytesToRead} bytes, got {bytesRead}.");

            Span<float> flatFloats = MemoryMarshal.Cast<byte, float>(buffer.AsSpan(0, bytesToRead));
            
            float[][] features = new float[windowSamples][];
            for (int i = 0; i < windowSamples; i++)
            {
                features[i] = new float[featureDimension];
                flatFloats.Slice(i * featureDimension, featureDimension).CopyTo(features[i]);
            }
            return features;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Closes all files.</summary>
    public void Dispose()
    {
        foreach (var fs in _openTrainingStreams.Values) fs.Dispose();
        foreach (var fs in _openCrossValidationStreams.Values) fs.Dispose();
        GC.SuppressFinalize(this);
    }
}