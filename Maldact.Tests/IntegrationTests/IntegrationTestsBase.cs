using System.Text.Json;
using Maldact.Backend.ML.Packaging;
using Maldact.Backend.ML.Training.Data;
using Maldact.CLI.Common;
using Maldact.CLI.Composition;
using Maldact.Client.Indexing;
using Maldact.Core.Config.ConfigDefinitions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Testing;

namespace Maldact.Tests.IntegrationTests;

/// <summary>Base class for tests that run CLI commands in a temporary directory with captured output.</summary>
public abstract class IntegrationTestBase : IDisposable
{
    
    protected readonly PreprocessingContract _sampleContract;
    protected readonly DatasetManifest _sampleManifest;
    protected readonly DatasetManifest _sampleBakedManifest;
    protected readonly ModelSpecification _sampleModelSpec;
    protected readonly TrainingConfiguration _sampleTrainingConfig;
    
    protected string TestDirectory { get; }
    /// <summary>Captured standard output.</summary>
    protected TestConsole Out { get; }
    
    /// <summary>Captured standard error.</summary>
    protected TestConsole Error { get; }

    /// <summary>The consoles that commands write to.</summary>
    protected Terminal Terminal { get; }

    /// <summary>The services that commands use. Replacements can be added at any time.</summary>
    protected IServiceCollection Services { get; }
    protected CommandApp App { get; }

    protected IntegrationTestBase()
    {
        TestDirectory = Path.Combine(Path.GetTempPath(), $"Maldact_Integration_{Guid.NewGuid():N}");
        Directory.CreateDirectory(TestDirectory);
        
        IndexingInvariantManager.OverrideSandboxPath(TestDirectory);
        
        Out = new TestConsole();
        Error = new TestConsole();
        
        // redirect the CLI's output to the captured consoles
        Terminal = new Terminal { Out = Out, Error = Error };
        AnsiConsole.Console = Out;
        
        Services = new ServiceCollection().AddMaldactCli();
        Services.AddSingleton<ITerminal>(Terminal);

        App = CliApp.Create(Services);
        App.Configure(config => config.ConfigureConsole(Out));
        
        // 1. Model specification
        _sampleModelSpec = new ModelSpecification
        {
            Name = "Integration_CNN_v1",
            Algorithm = ModelSpecification.AlgorithmType.Cnn,
            InputDimension = 2,   // Matches the feature count of your dataset stream
            OutputDimension = 2,  // Matches the number of target classes ("Idle", "Active")
            WindowSize = 10,
            WindowStride = 2,
            OverlapPoolingMethod = ModelSpecification.ResultOverlapTimePoolingMethod.Max,
            Cnn = new CnnParameters
            {
                ChannelSizes = new[] { 16 },
                KernelSize = 3,
                Stride = 1
            }
        };

        // 2. Training configuration
        _sampleTrainingConfig = new TrainingConfiguration
        {
            Device = TrainingConfiguration.DeviceType.Cpu,
            ConsolidationAlgorithms = TrainingConfiguration.ConsolidationAlgorithm.BasicAttention,
            MaxEpochs = 50,          
            BatchesPerEpoch = 10,    
            LearningRate = 0.05,     // High, so that training takes only a few epochs
            Patience = 10,           // High enough not to stop before the model has learned the events
            
            BatchSize = 1,            
            RandomSeed = 1337
        };

        // 3. Dataset manifest
        _sampleManifest = new DatasetManifest
        {
            DatasetName = "Integration_Mock_Dataset",
            GlobalSampleRateHz = 100.0,
            Classes = new[] { "Idle", "Active" },
            TrainingStreams = new List<StreamManifest>
            {
                new() 
                { 
                    FileName = "train_01.bin", 
                    DurationMs = 2000, 
                    Events = new List<EventManifest> { new() { ClassLabel = "Active", StartMs = 500, EndMs = 1500 } } 
                }
            },
            CrossValidationStreams = new List<StreamManifest>
            {
                new() 
                { 
                    FileName = "val_01.bin", 
                    DurationMs = 1000, 
                    Events = new List<EventManifest> { new() { ClassLabel = "Idle", StartMs = 0, EndMs = 1000 } } 
                }
            }
        };
    
        _sampleContract = new PreprocessingContract
        {
            InputDimension = 2,
            InputSampleRate = 100.0,
            Pipeline = new List<PreprocessingStep>
            {
                new() { Type = PreprocessingStep.PreprocessingStepType.Imputation, Imputation = new ImputationOptions { Method = ImputationOptions.ImputationMethod.ForwardFill } }
            },
            FinalReshaping = new ReshapingOptions { Method = ReshapingOptions.ReshapeMethod.Strict, TargetDimension = 2 }
        };
    
        _sampleBakedManifest = _sampleManifest with
        {
            Preprocessing = _sampleContract
        };
    }

    /// <summary>Makes <c>server start</c> serve this artifact instead of loading one from disk.</summary>
    protected void UseArtifact(DeploymentArtifact artifact) =>
        Services.AddSingleton(Mock.Of<IArtifactLoader>(l => l.LoadAsync(It.IsAny<string>()) == Task.FromResult(artifact)));

    /// <summary>Makes <c>stream</c> read this stream instead of standard input.</summary>
    protected void UseStandardInput(Stream stream)
    {
        var input = new StreamInput(stream, "stdin");
        Services.AddSingleton(Mock.Of<IStreamInputSource>(s => s.Open(null) == input));
    }

    /// <summary>Writes a configuration to a JSON file and returns its path.</summary>
    protected string WriteConfigFile<T>(string fileName, T data) where T : class
    {
        string filePath = Path.Combine(TestDirectory, fileName);
        string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(filePath, json);
        return filePath;
    }

    public virtual void Dispose()
    {
        Terminal.Out.Clear();
        Terminal.Error.Clear();

        if (Directory.Exists(TestDirectory))
        {
            try { Directory.Delete(TestDirectory, recursive: true); } catch { /* bypass active file locks */ }
        }
    }
}